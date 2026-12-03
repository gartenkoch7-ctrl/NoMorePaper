"""The API client: request shape, error classes and the exact v1 JSON."""

from __future__ import annotations

from datetime import date, time

import aiohttp
import pytest
from homeassistant.core import HomeAssistant
from homeassistant.helpers.aiohttp_client import async_get_clientsession
from pytest_homeassistant_custom_component.test_util.aiohttp import AiohttpClientMocker

from custom_components.nomorepaper.api import (
    NoMorePaperAuthError,
    NoMorePaperClient,
    NoMorePaperConnectionError,
    NoMorePaperResponseError,
    normalize_base_url,
    parse_deadline,
)

from .conftest import DEADLINES, TOKEN, URL


def _client(hass: HomeAssistant, url: str = URL) -> NoMorePaperClient:
    return NoMorePaperClient(async_get_clientsession(hass), url, TOKEN)


async def test_summary_sends_bearer_token(hass: HomeAssistant, server: AiohttpClientMocker) -> None:
    summary = await _client(hass).async_get_summary()

    assert (summary.to_review, summary.new_documents_7_days) == (2, 5)
    assert (summary.open_deadlines, summary.overdue_deadlines) == (4, 1)
    _, url, _, headers = server.mock_calls[0]
    assert str(url) == f"{URL}/api/v1/summary"
    assert headers["Authorization"] == f"Bearer {TOKEN}"


async def test_deadlines_are_mapped(hass: HomeAssistant, server: AiohttpClientMocker) -> None:
    payment, appointment, cancellation = await _client(hass).async_get_deadlines()

    assert payment.kind == "payment"
    assert payment.due_date == date(2026, 12, 5)
    assert payment.due_time is None
    assert payment.link == "https://nomorepaper.example.ts.net/documents/1"
    assert payment.remind_on == date(2026, 12, 3)
    assert appointment.due_time == time(14, 30)
    assert appointment.link is None
    assert cancellation.overdue is True


@pytest.mark.parametrize("status", [401, 403])
async def test_rejected_token(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, status: int
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=status)

    with pytest.raises(NoMorePaperAuthError):
        await _client(hass).async_get_summary()


async def test_unreachable_server(hass: HomeAssistant, aioclient_mock: AiohttpClientMocker) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", exc=aiohttp.ClientConnectionError("secret-host"))

    with pytest.raises(NoMorePaperConnectionError) as error:
        await _client(hass).async_get_summary()
    # The error text of aiohttp may name the address: only the class travels on.
    assert "secret-host" not in str(error.value)


@pytest.mark.parametrize("status", [404, 500, 302])
async def test_unexpected_status(
    hass: HomeAssistant, aioclient_mock: AiohttpClientMocker, status: int
) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", status=status)

    with pytest.raises(NoMorePaperResponseError):
        await _client(hass).async_get_summary()


async def test_wrong_shape(hass: HomeAssistant, aioclient_mock: AiohttpClientMocker) -> None:
    aioclient_mock.get(f"{URL}/api/v1/summary", json={"hello": "world"})
    aioclient_mock.get(f"{URL}/api/v1/deadlines", json={"not": "a list"})

    with pytest.raises(NoMorePaperResponseError):
        await _client(hass).async_get_summary()
    with pytest.raises(NoMorePaperResponseError):
        await _client(hass).async_get_deadlines()


def test_deadline_with_bad_date_is_a_response_error() -> None:
    with pytest.raises(NoMorePaperResponseError):
        parse_deadline({**DEADLINES[0], "dueDate": "tomorrow"})


@pytest.mark.parametrize(
    ("typed", "expected"),
    [
        ("https://Nomorepaper.example.ts.net/", URL),
        ("  http://192.168.1.5:8080/some/path ", "http://192.168.1.5:8080"),
    ],
)
def test_normalize_base_url(typed: str, expected: str) -> None:
    assert normalize_base_url(typed) == expected


@pytest.mark.parametrize(
    "typed", ["", "nomorepaper.local", "ftp://host", "https://", "https://user:pw@host"]
)
def test_normalize_base_url_rejects(typed: str) -> None:
    with pytest.raises(ValueError, match="http"):
        normalize_base_url(typed)


@pytest.mark.parametrize(("key", "value"), [("title", None), ("id", 5), ("confirmed", "false")])
def test_deadline_with_wrong_type_is_a_response_error(key: str, value: object) -> None:
    with pytest.raises(NoMorePaperResponseError):
        parse_deadline({**DEADLINES[0], key: value})
