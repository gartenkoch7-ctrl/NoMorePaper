"""Calendar "NoMorePaper Fristen": all-day deadlines and timed appointments."""

from __future__ import annotations

from datetime import UTC, datetime

import pytest
from freezegun.api import FrozenDateTimeFactory
from homeassistant.core import HomeAssistant
from homeassistant.util import dt as dt_util
from pytest_homeassistant_custom_component.common import MockConfigEntry
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from .conftest import entity_id, set_up


@pytest.fixture(autouse=True)
def _today(freezer: FrozenDateTimeFactory) -> None:
    freezer.move_to("2026-12-03 12:00:00+00:00")


async def _events(hass: HomeAssistant, calendar: str) -> list[dict]:
    result = await hass.services.async_call(
        "calendar",
        "get_events",
        {
            "entity_id": calendar,
            "start_date_time": datetime(2026, 11, 1, tzinfo=UTC),
            "end_date_time": datetime(2027, 1, 31, tzinfo=UTC),
        },
        blocking=True,
        return_response=True,
    )
    return result[calendar]["events"]


async def test_events_follow_the_deadlines(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)
    calendar = entity_id(hass, entry, "calendar", "deadlines")

    events = await _events(hass, calendar)

    # Sorted by day; the overdue one is still listed on its day.
    assert [e["summary"] for e in events] == [
        "Kündigung: Kfz-Versicherung",
        "Zahlung: Stadtwerke",
        "Termin: Zahnarzt",
    ]
    payment = events[1]
    assert payment["start"] == "2026-12-05"
    assert payment["end"] == "2026-12-06"
    assert payment["description"] == "https://nomorepaper.example.ts.net/documents/1"
    appointment = events[2]
    start = dt_util.parse_datetime(appointment["start"])
    assert (start.year, start.month, start.day, start.hour, start.minute) == (2026, 12, 10, 14, 30)


async def test_current_event_is_the_next_one(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)

    state = hass.states.get(entity_id(hass, entry, "calendar", "deadlines"))

    # Overdue deadlines are over for the calendar; the payment on the 5th is next.
    assert state.attributes["message"] == "Zahlung: Stadtwerke"
    assert state.state == "off"


async def test_empty_calendar(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    base = "https://nomorepaper.example.ts.net/api/v1"
    aioclient_mock.get(
        f"{base}/summary",
        json={"toReview": 0, "newDocuments7Days": 0, "openDeadlines": 0, "overdueDeadlines": 0},
    )
    aioclient_mock.get(f"{base}/deadlines", json=[])
    aioclient_mock.get(f"{base}/contracts", json=[])

    await set_up(hass, entry)

    state = hass.states.get(entity_id(hass, entry, "calendar", "deadlines"))
    assert state.state == "off"
    assert "message" not in state.attributes
