"""Contract sensors: price in ct, cost of the year, days to cancellation, and their lifecycle."""

from __future__ import annotations

from datetime import date, timedelta
from typing import Any

import pytest
from freezegun.api import FrozenDateTimeFactory
from homeassistant.core import HomeAssistant
from pytest_homeassistant_custom_component.common import (
    MockConfigEntry,
    async_fire_time_changed,
)
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from custom_components.nomorepaper.api import Contract
from custom_components.nomorepaper.const import UPDATE_INTERVAL
from custom_components.nomorepaper.contract_sensor import days_to_cancellation, price_in_cents

from .conftest import CONTRACTS, URL, entity_id, set_up

POWER = "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"
GAS = "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"


@pytest.fixture(autouse=True)
def _today(freezer: FrozenDateTimeFactory) -> None:
    freezer.move_to("2026-12-03 12:00:00+00:00")


def _contract(**change: Any) -> Contract:
    base = {
        "id": "c",
        "commodity": "electricity",
        "provider": "P",
        "current_price": 0.3,
        "price_unit": "kWh",
        "price_currency": "EUR",
        "year_cost": None,
        "year_cost_currency": None,
        "year_cost_estimated": False,
        "cancellation_date": None,
    }
    return Contract(**{**base, **change})


@pytest.mark.parametrize(
    ("price", "unit", "expected"),
    [
        (0.312, "kWh", (31.2, "ct/kWh")),
        (95.0, "MWh", (9.5, "ct/kWh")),
        (4.2, "m3", (420.0, "ct/m³")),
        (0.3, "stück", None),
        (None, "kWh", None),
        (0.3, None, None),
    ],
)
def test_price_in_cents(price: float | None, unit: str | None, expected: Any) -> None:
    assert price_in_cents(_contract(current_price=price, price_unit=unit)) == expected


def test_days_to_cancellation() -> None:
    today = date(2026, 12, 3)

    assert days_to_cancellation(_contract(cancellation_date=date(2026, 12, 23)), today) == 20
    assert days_to_cancellation(_contract(cancellation_date=today), today) == 0
    assert days_to_cancellation(_contract(cancellation_date=date(2026, 12, 2)), today) is None
    assert days_to_cancellation(_contract(), today) is None


async def test_sensors_of_a_contract(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)

    price = hass.states.get(entity_id(hass, entry, "sensor", f"contract_{POWER}_price"))
    assert price.state == "31.2"
    assert price.attributes["unit_of_measurement"] == "ct/kWh"
    cost = hass.states.get(entity_id(hass, entry, "sensor", f"contract_{POWER}_year_cost"))
    assert cost.state == "1234.57"
    assert cost.attributes["unit_of_measurement"] == "EUR"
    assert cost.attributes["estimated"] is True
    days = hass.states.get(entity_id(hass, entry, "sensor", f"contract_{POWER}_cancellation_days"))
    assert days.state == "20"
    assert days.attributes["cancellation_date"] == "2026-12-23"


async def test_unknown_figures_are_unknown_not_zero(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)

    assert hass.states.get(entity_id(hass, entry, "sensor", f"contract_{GAS}_price")).state == "9.5"
    for key in ("year_cost", "cancellation_days"):
        state = hass.states.get(entity_id(hass, entry, "sensor", f"contract_{GAS}_{key}"))
        assert state.state == "unknown", key


async def test_sensor_names_carry_commodity_and_provider(
    hass: HomeAssistant, server: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    await set_up(hass, entry)

    state = hass.states.get(entity_id(hass, entry, "sensor", f"contract_{POWER}_price"))
    assert state.name == "NoMorePaper Electricity price Stadtwerke"


async def test_without_contracts_there_are_no_contract_sensors(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, entry: MockConfigEntry
) -> None:
    aioclient_mock.get(
        f"{URL}/api/v1/summary",
        json={"toReview": 0, "newDocuments7Days": 0, "openDeadlines": 0, "overdueDeadlines": 0},
    )
    aioclient_mock.get(f"{URL}/api/v1/deadlines", json=[])
    aioclient_mock.get(f"{URL}/api/v1/contracts", status=404)

    await set_up(hass, entry)

    assert not [s for s in hass.states.async_all("sensor") if "contract" in s.entity_id]
    assert hass.states.get(entity_id(hass, entry, "sensor", "to_review")).state == "0"


async def test_a_new_contract_gets_sensors_and_an_ended_one_becomes_unavailable(
    hass: HomeAssistant,
    aioclient_mock: AiohttpClientMocker,
    server: AiohttpClientMocker,
    entry: MockConfigEntry,
    freezer: FrozenDateTimeFactory,
) -> None:
    await set_up(hass, entry)
    new_id = "cccccccc-cccc-cccc-cccc-cccccccccccc"
    newer = {**CONTRACTS[1], "id": new_id, "commodity": "Water"}
    aioclient_mock.clear_requests()
    aioclient_mock.get(
        f"{URL}/api/v1/summary",
        json={"toReview": 0, "newDocuments7Days": 0, "openDeadlines": 0, "overdueDeadlines": 0},
    )
    aioclient_mock.get(f"{URL}/api/v1/deadlines", json=[])
    aioclient_mock.get(f"{URL}/api/v1/contracts", json=[CONTRACTS[0], newer])

    freezer.tick(UPDATE_INTERVAL + timedelta(seconds=1))
    async_fire_time_changed(hass)
    await hass.async_block_till_done()

    assert (
        hass.states.get(entity_id(hass, entry, "sensor", f"contract_{new_id}_price")).state == "9.5"
    )
    ended = hass.states.get(entity_id(hass, entry, "sensor", f"contract_{GAS}_price"))
    assert ended.state == "unavailable"
    assert (
        hass.states.get(entity_id(hass, entry, "sensor", f"contract_{POWER}_price")).state == "31.2"
    )
