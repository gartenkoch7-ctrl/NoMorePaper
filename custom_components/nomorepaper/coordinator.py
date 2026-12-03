"""Polls the NoMorePaper server and shares the answer with all entities."""

from __future__ import annotations

import logging
from dataclasses import dataclass, field

from homeassistant.config_entries import ConfigEntry
from homeassistant.core import HomeAssistant
from homeassistant.exceptions import ConfigEntryAuthFailed
from homeassistant.helpers.update_coordinator import DataUpdateCoordinator, UpdateFailed

from .api import (
    Contract,
    Deadline,
    NoMorePaperAuthError,
    NoMorePaperClient,
    NoMorePaperError,
    Summary,
)
from .const import DOMAIN, UPDATE_INTERVAL

_LOGGER = logging.getLogger(__name__)

type NoMorePaperConfigEntry = ConfigEntry[NoMorePaperCoordinator]


@dataclass(frozen=True, slots=True)
class NoMorePaperData:
    """One poll: the counters and the deadlines."""

    summary: Summary
    deadlines: list[Deadline]
    # Empty on a server without the contracts endpoint (before M6).
    contracts: list[Contract] = field(default_factory=list)


class NoMorePaperCoordinator(DataUpdateCoordinator[NoMorePaperData]):
    """Fetches summary and deadlines every five minutes."""

    config_entry: NoMorePaperConfigEntry

    def __init__(
        self,
        hass: HomeAssistant,
        config_entry: NoMorePaperConfigEntry,
        client: NoMorePaperClient,
    ) -> None:
        super().__init__(
            hass,
            _LOGGER,
            config_entry=config_entry,
            name=DOMAIN,
            update_interval=UPDATE_INTERVAL,
        )
        self.client = client

    async def _async_update_data(self) -> NoMorePaperData:
        try:
            summary = await self.client.async_get_summary()
            deadlines = await self.client.async_get_deadlines()
            contracts = await self.client.async_get_contracts()
        except NoMorePaperAuthError as err:
            # Starts the reauth flow: the user pastes a new token.
            raise ConfigEntryAuthFailed("The API token was rejected") from err
        except NoMorePaperError as err:
            raise UpdateFailed(f"NoMorePaper is not reachable: {type(err).__name__}") from err
        return NoMorePaperData(summary=summary, deadlines=deadlines, contracts=contracts)
