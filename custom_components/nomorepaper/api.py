"""Client for the NoMorePaper integration API v1 (ADR-0007, ADR-0028).

Deliberately free of Home Assistant imports so it stays testable on its own.
The API token is only ever sent in the ``Authorization`` header and never logged.
"""

from __future__ import annotations

from dataclasses import dataclass
from datetime import date, time
from typing import Any
from urllib.parse import urlsplit

import aiohttp

from .const import (
    API_CONTRACTS_PATH,
    API_DEADLINES_PATH,
    API_SUMMARY_PATH,
    REQUEST_TIMEOUT_SECONDS,
)


class NoMorePaperError(Exception):
    """Base class of all errors of this client."""


class NoMorePaperConnectionError(NoMorePaperError):
    """The server could not be reached (network, timeout, TLS)."""


class NoMorePaperAuthError(NoMorePaperError):
    """The server rejected the token (HTTP 401/403)."""


class NoMorePaperResponseError(NoMorePaperError):
    """The server answered, but not with what API v1 promises."""


class NoMorePaperNotJsonError(NoMorePaperResponseError):
    """HTTP 200, but the body is not JSON."""


class NoMorePaperNotFoundError(NoMorePaperResponseError):
    """HTTP 404: the server does not know the address (an older NoMorePaper)."""


@dataclass(frozen=True, slots=True)
class Summary:
    """Numbers of ``GET /api/v1/summary``."""

    to_review: int
    new_documents_7_days: int
    open_deadlines: int
    overdue_deadlines: int


@dataclass(frozen=True, slots=True)
class Deadline:
    """One entry of ``GET /api/v1/deadlines``: only what a calendar event shows."""

    id: str
    kind: str
    due_date: date
    due_time: time | None
    title: str
    link: str | None
    remind_on: date
    confirmed: bool
    overdue: bool


@dataclass(frozen=True, slots=True)
class Contract:
    """One entry of ``GET /api/v1/contracts``: an active contract of the household.

    ``current_price`` is the gross working price per ``price_unit`` in the major currency unit
    (0.312 is 31.2 ct); every figure may be unknown (``None``).
    """

    id: str
    # Lower case: "electricity", "gas", "water", "districtheating" (more may be added).
    commodity: str
    provider: str
    current_price: float | None
    price_unit: str | None
    price_currency: str | None
    year_cost: float | None
    year_cost_currency: str | None
    year_cost_estimated: bool
    cancellation_date: date | None


def normalize_base_url(value: str) -> str:
    """Return ``scheme://host[:port]`` without trailing slash, or raise ``ValueError``."""
    parts = urlsplit(value.strip())
    if parts.scheme not in ("http", "https") or not parts.netloc:
        raise ValueError("The address must start with http:// or https://")
    if parts.username or parts.password:
        # The token travels in a header; credentials in the address would end up stored in clear.
        raise ValueError("The address must not contain a user name or password (http://)")
    # A path would only be a typing mistake: the API lives at the root of the server.
    return f"{parts.scheme}://{parts.netloc}".lower()


def _typed[T](raw: dict[str, Any], key: str, kind: type[T]) -> T:
    value = raw[key]
    if not isinstance(value, kind):
        raise TypeError(key)
    return value


def _int(raw: dict[str, Any], key: str) -> int:
    value = raw[key]
    if isinstance(value, bool) or not isinstance(value, int):
        raise TypeError(key)
    return value


def parse_summary(raw: Any) -> Summary:
    """Map the summary JSON; raises ``NoMorePaperResponseError`` if its shape differs."""
    try:
        return Summary(
            to_review=_int(raw, "toReview"),
            new_documents_7_days=_int(raw, "newDocuments7Days"),
            open_deadlines=_int(raw, "openDeadlines"),
            overdue_deadlines=_int(raw, "overdueDeadlines"),
        )
    except (KeyError, TypeError) as err:
        raise NoMorePaperResponseError("Unexpected summary format") from err


def parse_deadline(raw: Any) -> Deadline:
    """Map one deadline JSON object; raises ``NoMorePaperResponseError`` on a different shape."""
    try:
        due_time = raw.get("dueTime")
        link = raw.get("link")
        return Deadline(
            id=_typed(raw, "id", str),
            # Lower case: the server writes the enum name as is ("Payment").
            kind=_typed(raw, "kind", str).lower(),
            due_date=date.fromisoformat(raw["dueDate"]),
            due_time=time.fromisoformat(due_time) if due_time else None,
            title=_typed(raw, "title", str),
            link=str(link) if link else None,
            remind_on=date.fromisoformat(raw["remindOn"]),
            confirmed=_typed(raw, "confirmed", bool),
            overdue=_typed(raw, "overdue", bool),
        )
    except (KeyError, TypeError, ValueError, AttributeError) as err:
        raise NoMorePaperResponseError("Unexpected deadline format") from err


def _optional(raw: dict[str, Any], key: str, kind: type | tuple[type, ...]) -> Any:
    """A value that may be missing or ``null``; if present it must have the right type."""
    value = raw.get(key)
    if value is None:
        return None
    if isinstance(value, bool) or not isinstance(value, kind):
        raise TypeError(key)
    return value


def parse_contract(raw: Any) -> Contract:
    """Map one contract JSON object; raises ``NoMorePaperResponseError`` on a different shape."""
    try:
        cancellation = _optional(raw, "cancellationDate", str)
        price = _optional(raw, "currentPrice", (int, float))
        year_cost = _optional(raw, "yearCost", (int, float))
        return Contract(
            id=_typed(raw, "id", str),
            commodity=_typed(raw, "commodity", str).lower(),
            provider=_typed(raw, "provider", str),
            current_price=None if price is None else float(price),
            price_unit=_optional(raw, "priceUnit", str),
            price_currency=_optional(raw, "priceCurrency", str),
            year_cost=None if year_cost is None else float(year_cost),
            year_cost_currency=_optional(raw, "yearCostCurrency", str),
            year_cost_estimated=_typed(raw, "yearCostEstimated", bool),
            cancellation_date=date.fromisoformat(cancellation) if cancellation else None,
        )
    except (KeyError, TypeError, ValueError, AttributeError) as err:
        raise NoMorePaperResponseError("Unexpected contract format") from err


class NoMorePaperClient:
    """Reads the v1 endpoints with a bearer token."""

    def __init__(self, session: aiohttp.ClientSession, base_url: str, token: str) -> None:
        self._session = session
        self._base_url = normalize_base_url(base_url)
        self._token = token

    async def async_get_summary(self) -> Summary:
        """Fetch the counters."""
        return parse_summary(await self._get(API_SUMMARY_PATH))

    async def async_get_deadlines(self) -> list[Deadline]:
        """Fetch the deadlines within the server's window."""
        raw = await self._get(API_DEADLINES_PATH)
        if not isinstance(raw, list):
            raise NoMorePaperResponseError("Unexpected deadlines format")
        return [parse_deadline(item) for item in raw]

    async def async_get_contracts(self) -> list[Contract]:
        """Fetch the active contracts; a server without contracts (older NoMorePaper) has none."""
        try:
            raw = await self._get(API_CONTRACTS_PATH)
        except (NoMorePaperNotFoundError, NoMorePaperNotJsonError):
            # An older server answers an unknown address with its web page (200, HTML), not 404.
            return []
        if not isinstance(raw, list):
            raise NoMorePaperResponseError("Unexpected contracts format")
        return [parse_contract(item) for item in raw]

    async def _get(self, path: str) -> Any:
        try:
            async with self._session.get(
                f"{self._base_url}{path}",
                headers={"Authorization": f"Bearer {self._token}", "Accept": "application/json"},
                timeout=aiohttp.ClientTimeout(total=REQUEST_TIMEOUT_SECONDS),
                # A redirect would carry the request to a place the user never entered.
                allow_redirects=False,
            ) as response:
                if response.status in (401, 403):
                    raise NoMorePaperAuthError("The server rejected the API token")
                if response.status == 404:
                    raise NoMorePaperNotFoundError("The server does not know this address")
                if response.status in (301, 302, 307, 308):
                    raise NoMorePaperResponseError(
                        "The server redirects: check http:// or https://"
                    )
                if response.status != 200:
                    raise NoMorePaperResponseError(f"Unexpected HTTP status {response.status}")
                return await response.json(content_type=None)
        except NoMorePaperError:
            raise
        except (aiohttp.ClientError, TimeoutError) as err:
            # Only the error class, never its text: it may contain the address.
            raise NoMorePaperConnectionError(type(err).__name__) from err
        except ValueError as err:
            raise NoMorePaperNotJsonError("The answer is not valid JSON") from err
