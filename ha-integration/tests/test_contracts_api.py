"""The contracts endpoint of the client: parsing, the 404 of older servers, wrong shapes."""

from __future__ import annotations

from datetime import date
from typing import Any

import pytest
from homeassistant.core import HomeAssistant
from homeassistant.helpers.aiohttp_client import async_get_clientsession
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from custom_components.nomorepaper.api import (
    NoMorePaperAuthError,
    NoMorePaperClient,
    NoMorePaperResponseError,
    parse_contract,
)

from .conftest import CONTRACTS, TOKEN, URL


def _client(hass: HomeAssistant) -> NoMorePaperClient:
    return NoMorePaperClient(async_get_clientsession(hass), URL, TOKEN)


async def test_contracts_are_parsed(hass: HomeAssistant, server: AiohttpClientMocker) -> None:
    contracts = await _client(hass).async_get_contracts()

    assert [c.commodity for c in contracts] == ["electricity", "gas"]
    power = contracts[0]
    assert power.provider == "Stadtwerke"
    assert power.current_price == 0.312
    assert power.price_unit == "kWh"
    assert power.year_cost_estimated is True
    assert power.cancellation_date == date(2026, 12, 23)
    gas = contracts[1]
    assert gas.year_cost is None
    assert gas.cancellation_date is None


async def test_an_older_server_without_the_endpoint_has_no_contracts(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/contracts", status=404)

    assert await _client(hass).async_get_contracts() == []


async def test_an_older_server_answering_with_its_web_page_has_no_contracts(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/contracts", text="<!DOCTYPE html><html></html>")

    assert await _client(hass).async_get_contracts() == []


async def test_a_rejected_token_is_not_swallowed(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/contracts", status=403)

    with pytest.raises(NoMorePaperAuthError):
        await _client(hass).async_get_contracts()


async def test_a_wrong_list_shape_is_refused(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/contracts", json={"not": "a list"})

    with pytest.raises(NoMorePaperResponseError):
        await _client(hass).async_get_contracts()


@pytest.mark.parametrize(
    "change",
    [
        {"id": 5},
        {"provider": None},
        {"currentPrice": "0.3"},
        {"currentPrice": True},
        {"yearCostEstimated": "yes"},
        {"cancellationDate": "not-a-date"},
    ],
)
def test_a_wrong_contract_is_refused(change: dict[str, Any]) -> None:
    with pytest.raises(NoMorePaperResponseError):
        parse_contract({**CONTRACTS[0], **change})


def test_a_contract_with_only_the_required_fields_is_fine() -> None:
    contract = parse_contract(
        {"id": "x", "commodity": "Water", "provider": "W", "yearCostEstimated": False}
    )

    assert contract.commodity == "water"
    assert contract.current_price is None
    assert contract.cancellation_date is None
