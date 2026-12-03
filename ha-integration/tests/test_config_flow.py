"""Config flow: setup (ok, 401, unreachable, wrong server, duplicate) and reauth."""

from __future__ import annotations

import aiohttp
from homeassistant import config_entries
from homeassistant.const import CONF_URL
from homeassistant.core import HomeAssistant
from homeassistant.data_entry_flow import FlowResultType
from pytest_homeassistant_custom_component.common import MockConfigEntry
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from custom_components.nomorepaper.const import CONF_TOKEN, DOMAIN

from .conftest import SUMMARY, TOKEN, URL, set_up


async def _start(hass: HomeAssistant, url: str = URL, token: str = TOKEN) -> dict:
    result = await hass.config_entries.flow.async_init(
        DOMAIN, context={"source": config_entries.SOURCE_USER}
    )
    assert result["type"] is FlowResultType.FORM
    return await hass.config_entries.flow.async_configure(
        result["flow_id"], {CONF_URL: url, CONF_TOKEN: token}
    )


async def test_user_flow_creates_entry(hass: HomeAssistant, server: AiohttpClientMocker) -> None:
    # Typed with a trailing slash and a capital: stored normalized.
    result = await _start(hass, url="https://Nomorepaper.example.ts.net/", token=f"  {TOKEN} ")

    assert result["type"] is FlowResultType.CREATE_ENTRY
    assert result["data"] == {CONF_URL: URL, CONF_TOKEN: TOKEN}
    assert str(server.mock_calls[0][1]) == f"{URL}/api/v1/summary"


async def test_invalid_token(hass: HomeAssistant, aioclient_mock: AiohttpClientMocker) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=401)

    result = await _start(hass)

    assert result["type"] is FlowResultType.FORM
    assert result["errors"] == {"base": "invalid_auth"}


async def test_unreachable(hass: HomeAssistant, aioclient_mock: AiohttpClientMocker) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", exc=aiohttp.ClientConnectionError)

    result = await _start(hass)

    assert result["errors"] == {"base": "cannot_connect"}


async def test_not_a_nomorepaper_server(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=404)

    result = await _start(hass)

    assert result["errors"] == {"base": "invalid_response"}


async def test_invalid_url_is_not_sent(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker
) -> None:
    result = await _start(hass, url="nomorepaper.local")

    assert result["errors"] == {CONF_URL: "invalid_url"}
    assert aioclient_mock.call_count == 0


async def test_same_server_twice_is_aborted(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    entry.add_to_hass(hass)

    result = await _start(hass)

    assert result["type"] is FlowResultType.ABORT
    assert result["reason"] == "already_configured"


async def test_reauth_replaces_the_token(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=401)
    await set_up(hass, entry)
    aioclient_mock.clear_requests()
    aioclient_mock.get(f"{URL}/api/v1/summary", json=SUMMARY)
    aioclient_mock.get(f"{URL}/api/v1/deadlines", json=[])
    aioclient_mock.get(f"{URL}/api/v1/contracts", json=[])

    flow = next(iter(entry.async_get_active_flows(hass, {config_entries.SOURCE_REAUTH})))
    shown = await hass.config_entries.flow.async_configure(flow["flow_id"])
    assert shown["step_id"] == "reauth_confirm"
    result = await hass.config_entries.flow.async_configure(
        flow["flow_id"], {CONF_TOKEN: "nmp_NEW"}
    )
    await hass.async_block_till_done()

    assert result["type"] is FlowResultType.ABORT
    assert result["reason"] == "reauth_successful"
    assert entry.data[CONF_TOKEN] == "nmp_NEW"
    assert entry.data[CONF_URL] == URL
    assert aioclient_mock.mock_calls[0][3]["Authorization"] == "Bearer nmp_NEW"


async def test_reauth_with_wrong_token_stays(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=401)
    await set_up(hass, entry)

    flow = next(iter(entry.async_get_active_flows(hass, {config_entries.SOURCE_REAUTH})))
    result = await hass.config_entries.flow.async_configure(
        flow["flow_id"], {CONF_TOKEN: "nmp_STILLWRONG"}
    )

    assert result["type"] is FlowResultType.FORM
    assert result["errors"] == {"base": "invalid_auth"}
    assert entry.data[CONF_TOKEN] == TOKEN
