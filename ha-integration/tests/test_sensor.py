"""Sensors: counters, next deadline and today's reminders (with the list in the attribute)."""

from __future__ import annotations

import pytest
from freezegun.api import FrozenDateTimeFactory
from homeassistant.core import HomeAssistant
from pytest_homeassistant_custom_component.common import MockConfigEntry
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from .conftest import entity_id, set_up


@pytest.fixture(autouse=True)
def _today(freezer: FrozenDateTimeFactory) -> None:
    # Midday UTC is the same calendar day in the test time zone (US/Pacific).
    freezer.move_to("2026-12-03 12:00:00+00:00")


@pytest.mark.parametrize(
    ("key", "state"),
    [
        ("to_review", "2"),
        ("new_documents", "5"),
        ("open_deadlines", "4"),
        ("overdue_deadlines", "1"),
        ("reminders_today", "1"),
        # The earliest deadline that is not overdue.
        ("next_deadline", "2026-12-05"),
    ],
)
async def test_sensor_values(
    hass: HomeAssistant,
    server: AiohttpClientMocker,
    entry: MockConfigEntry,
    key: str,
    state: str,
) -> None:
    await set_up(hass, entry)

    assert hass.states.get(entity_id(hass, entry, "sensor", key)).state == state


async def test_reminders_list_is_in_the_attribute(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)

    attributes = hass.states.get(entity_id(hass, entry, "sensor", "reminders_today")).attributes

    assert attributes["deadlines"] == [
        {
            "title": "Zahlung: Stadtwerke",
            "kind": "payment",
            "due_date": "2026-12-05",
            "link": "https://nomorepaper.example.ts.net/documents/1",
        }
    ]


async def test_next_deadline_names_the_deadline(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)

    attributes = hass.states.get(entity_id(hass, entry, "sensor", "next_deadline")).attributes

    assert attributes["title"] == "Zahlung: Stadtwerke"
    assert attributes["kind"] == "payment"


async def test_no_deadlines(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    aioclient_mock.get(
        "https://nomorepaper.example.ts.net/api/v1/summary",
        json={"toReview": 0, "newDocuments7Days": 0, "openDeadlines": 0, "overdueDeadlines": 0},
    )
    aioclient_mock.get("https://nomorepaper.example.ts.net/api/v1/deadlines", json=[])
    aioclient_mock.get("https://nomorepaper.example.ts.net/api/v1/contracts", json=[])

    await set_up(hass, entry)

    assert hass.states.get(entity_id(hass, entry, "sensor", "next_deadline")).state == "unknown"
    reminders = hass.states.get(entity_id(hass, entry, "sensor", "reminders_today"))
    assert reminders.state == "0"
    assert reminders.attributes["deadlines"] == []
