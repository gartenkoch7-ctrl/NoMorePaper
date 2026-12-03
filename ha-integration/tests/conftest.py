"""Shared fixtures: a fake NoMorePaper server answered by ``aioclient_mock``."""

from __future__ import annotations

from typing import Any

import pytest
from homeassistant.const import CONF_URL
from homeassistant.core import HomeAssistant
from homeassistant.helpers import entity_registry as er
from pytest_homeassistant_custom_component.common import MockConfigEntry
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from custom_components.nomorepaper.const import CONF_TOKEN, DOMAIN

URL = "https://nomorepaper.example.ts.net"
# Not a real key: only the shape of one.
TOKEN = "nmp_TESTTOKENTESTTOKENTESTTOKENTESTTOKENTESTTOKEN2345"

# The exact JSON of the server (ASP.NET web defaults: camelCase, enum and dates as text).
SUMMARY: dict[str, Any] = {
    "toReview": 2,
    "newDocuments7Days": 5,
    "openDeadlines": 4,
    "overdueDeadlines": 1,
}

DEADLINES: list[dict[str, Any]] = [
    {
        "id": "11111111-1111-1111-1111-111111111111",
        "kind": "Payment",
        "dueDate": "2026-12-05",
        "dueTime": None,
        "title": "Zahlung: Stadtwerke",
        "link": "https://nomorepaper.example.ts.net/documents/1",
        "remindOn": "2026-12-03",
        "confirmed": False,
        "overdue": False,
    },
    {
        "id": "22222222-2222-2222-2222-222222222222",
        "kind": "Appointment",
        "dueDate": "2026-12-10",
        "dueTime": "14:30:00",
        "title": "Termin: Zahnarzt",
        "link": None,
        "remindOn": "2026-12-09",
        "confirmed": True,
        "overdue": False,
    },
    {
        "id": "33333333-3333-3333-3333-333333333333",
        "kind": "Cancellation",
        "dueDate": "2026-12-01",
        "dueTime": None,
        "title": "Kündigung: Kfz-Versicherung",
        "link": None,
        "remindOn": "2026-11-17",
        "confirmed": True,
        "overdue": True,
    },
]


# Prices as the server sends them: major currency unit (0.312 EUR = 31.2 ct) per kWh / m3.
CONTRACTS: list[dict[str, Any]] = [
    {
        "id": "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa",
        "commodity": "Electricity",
        "provider": "Stadtwerke",
        "currentPrice": 0.312,
        "priceUnit": "kWh",
        "priceCurrency": "EUR",
        "yearCost": 1234.567,
        "yearCostCurrency": "EUR",
        "yearCostEstimated": True,
        "cancellationDate": "2026-12-23",
    },
    {
        "id": "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb",
        "commodity": "Gas",
        "provider": "Gasversorger",
        "currentPrice": 95.0,
        "priceUnit": "MWh",
        "priceCurrency": "EUR",
        "yearCost": None,
        "yearCostCurrency": None,
        "yearCostEstimated": False,
        "cancellationDate": None,
    },
]


@pytest.fixture(autouse=True)
def _enable_custom_integrations(enable_custom_integrations: None) -> None:
    """Let Home Assistant find ``custom_components/nomorepaper``."""


@pytest.fixture
def server(aioclient_mock: AiohttpClientMocker) -> AiohttpClientMocker:
    """A healthy server."""
    aioclient_mock.get(f"{URL}/api/v1/summary", json=SUMMARY)
    aioclient_mock.get(f"{URL}/api/v1/deadlines", json=DEADLINES)
    aioclient_mock.get(f"{URL}/api/v1/contracts", json=CONTRACTS)
    return aioclient_mock


@pytest.fixture
def entry() -> MockConfigEntry:
    """A configured entry."""
    return MockConfigEntry(
        domain=DOMAIN, data={CONF_URL: URL, CONF_TOKEN: TOKEN}, unique_id=URL, title="NoMorePaper"
    )


async def set_up(hass: HomeAssistant, entry: MockConfigEntry) -> None:
    """Add the entry and let Home Assistant set it up."""
    entry.add_to_hass(hass)
    await hass.config_entries.async_setup(entry.entry_id)
    await hass.async_block_till_done()


def entity_id(hass: HomeAssistant, entry: MockConfigEntry, platform: str, key: str) -> str:
    """Entity id by unique id, so the tests do not depend on the translated names."""
    found = er.async_get(hass).async_get_entity_id(platform, DOMAIN, f"{entry.entry_id}_{key}")
    assert found is not None, key
    return found
