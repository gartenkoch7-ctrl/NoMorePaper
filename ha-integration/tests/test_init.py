"""Setup, retry, reauth trigger, unload and what the logs may contain."""

from __future__ import annotations

import logging
from datetime import timedelta

import aiohttp
import pytest
from freezegun.api import FrozenDateTimeFactory
from homeassistant.config_entries import SOURCE_REAUTH, ConfigEntryState
from homeassistant.core import HomeAssistant
from pytest_homeassistant_custom_component.common import MockConfigEntry, async_fire_time_changed
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from custom_components.nomorepaper.const import UPDATE_INTERVAL

from .conftest import DEADLINES, SUMMARY, TOKEN, URL, set_up


async def test_setup_and_unload(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)
    assert entry.state is ConfigEntryState.LOADED

    await hass.config_entries.async_unload(entry.entry_id)

    assert entry.state is ConfigEntryState.NOT_LOADED


async def test_rejected_token_starts_reauth(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=401)

    await set_up(hass, entry)

    assert entry.state is ConfigEntryState.SETUP_ERROR
    assert list(entry.async_get_active_flows(hass, {SOURCE_REAUTH}))


async def test_unreachable_server_is_retried(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", exc=aiohttp.ClientConnectionError)

    await set_up(hass, entry)

    assert entry.state is ConfigEntryState.SETUP_RETRY


async def test_polls_every_five_minutes(
    hass: HomeAssistant,
    aioclient_mock: AiohttpClientMocker,
    entry: MockConfigEntry,
    freezer: FrozenDateTimeFactory,
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", json=SUMMARY)
    aioclient_mock.get(f"{URL}/api/v1/deadlines", json=DEADLINES)
    aioclient_mock.get(f"{URL}/api/v1/contracts", json=[])
    await set_up(hass, entry)
    calls = aioclient_mock.call_count

    freezer.tick(UPDATE_INTERVAL + timedelta(seconds=1))
    async_fire_time_changed(hass)
    await hass.async_block_till_done()

    assert aioclient_mock.call_count == calls + 3


@pytest.mark.parametrize("failure", [401, 500])
async def test_no_token_in_logs(
    hass: HomeAssistant,
    aioclient_mock: AiohttpClientMocker,
    entry: MockConfigEntry,
    caplog: pytest.LogCaptureFixture,
    failure: int,
) -> None:
    caplog.set_level(logging.DEBUG)
    aioclient_mock.get(f"{URL}/api/v1/summary", status=failure)

    await set_up(hass, entry)
    await hass.config_entries.async_unload(entry.entry_id)

    assert TOKEN not in caplog.text
    # Not even a part of it: the log must not help guessing the key.
    assert TOKEN[:20] not in caplog.text
