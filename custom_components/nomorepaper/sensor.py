"""Sensors: counters from the summary, the next deadline and today's reminders."""

from __future__ import annotations

from collections.abc import Callable
from dataclasses import dataclass
from datetime import date, time
from typing import Any

from homeassistant.components.sensor import (
    SensorDeviceClass,
    SensorEntity,
    SensorEntityDescription,
    SensorStateClass,
)
from homeassistant.core import HomeAssistant
from homeassistant.helpers.entity_platform import AddConfigEntryEntitiesCallback
from homeassistant.util import dt as dt_util

from .api import Deadline
from .contract_sensor import async_track_contract_sensors
from .coordinator import NoMorePaperConfigEntry, NoMorePaperCoordinator, NoMorePaperData
from .entity import NoMorePaperEntity


@dataclass(frozen=True, kw_only=True)
class NoMorePaperSensorDescription(SensorEntityDescription):
    """A sensor and how to read its value (and optional attributes) from one poll."""

    value_fn: Callable[[NoMorePaperData, date], int | date | None]
    attrs_fn: Callable[[NoMorePaperData, date], dict[str, Any]] | None = None


def _describe(deadline: Deadline) -> dict[str, Any]:
    """What an automation needs to notify: the calendar title and the link, nothing more."""
    return {
        "title": deadline.title,
        "kind": deadline.kind,
        "due_date": deadline.due_date.isoformat(),
        "link": deadline.link,
    }


def _next_deadline(data: NoMorePaperData, today: date) -> Deadline | None:
    upcoming = [d for d in data.deadlines if not d.overdue and d.due_date >= today]
    return min(upcoming, key=lambda d: (d.due_date, d.due_time or time.min), default=None)


def _reminders(data: NoMorePaperData, today: date) -> list[Deadline]:
    return [d for d in data.deadlines if d.remind_on == today]


SENSORS: tuple[NoMorePaperSensorDescription, ...] = (
    NoMorePaperSensorDescription(
        key="to_review",
        translation_key="to_review",
        state_class=SensorStateClass.MEASUREMENT,
        value_fn=lambda data, _: data.summary.to_review,
    ),
    NoMorePaperSensorDescription(
        key="new_documents",
        translation_key="new_documents",
        state_class=SensorStateClass.MEASUREMENT,
        value_fn=lambda data, _: data.summary.new_documents_7_days,
    ),
    NoMorePaperSensorDescription(
        key="open_deadlines",
        translation_key="open_deadlines",
        state_class=SensorStateClass.MEASUREMENT,
        value_fn=lambda data, _: data.summary.open_deadlines,
    ),
    NoMorePaperSensorDescription(
        key="overdue_deadlines",
        translation_key="overdue_deadlines",
        state_class=SensorStateClass.MEASUREMENT,
        value_fn=lambda data, _: data.summary.overdue_deadlines,
    ),
    NoMorePaperSensorDescription(
        key="next_deadline",
        translation_key="next_deadline",
        device_class=SensorDeviceClass.DATE,
        value_fn=lambda data, today: d.due_date if (d := _next_deadline(data, today)) else None,
        attrs_fn=lambda data, today: _describe(d) if (d := _next_deadline(data, today)) else {},
    ),
    NoMorePaperSensorDescription(
        key="reminders_today",
        translation_key="reminders_today",
        state_class=SensorStateClass.MEASUREMENT,
        value_fn=lambda data, today: len(_reminders(data, today)),
        attrs_fn=lambda data, today: {"deadlines": [_describe(d) for d in _reminders(data, today)]},
    ),
)


async def async_setup_entry(
    hass: HomeAssistant,
    entry: NoMorePaperConfigEntry,
    async_add_entities: AddConfigEntryEntitiesCallback,
) -> None:
    """Create the sensors of one server."""
    coordinator = entry.runtime_data
    async_add_entities(NoMorePaperSensor(coordinator, description) for description in SENSORS)
    entry.async_on_unload(async_track_contract_sensors(coordinator, async_add_entities))


class NoMorePaperSensor(NoMorePaperEntity, SensorEntity):
    """One value of the last poll."""

    entity_description: NoMorePaperSensorDescription
    # Titles name correspondents: keep them out of the recorder database.
    _unrecorded_attributes = frozenset({"deadlines", "title", "link"})

    def __init__(
        self, coordinator: NoMorePaperCoordinator, description: NoMorePaperSensorDescription
    ) -> None:
        super().__init__(coordinator, description.key)
        self.entity_description = description

    @property
    def native_value(self) -> int | date | None:
        """Value of this sensor."""
        return self.entity_description.value_fn(self.coordinator.data, dt_util.now().date())

    @property
    def extra_state_attributes(self) -> dict[str, Any] | None:
        """Details for automations (the deadlines of today's reminder)."""
        if (attrs_fn := self.entity_description.attrs_fn) is None:
            return None
        return attrs_fn(self.coordinator.data, dt_util.now().date())
