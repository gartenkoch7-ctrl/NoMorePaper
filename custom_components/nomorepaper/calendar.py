"""Calendar "NoMorePaper Fristen": every deadline of ``/api/v1/deadlines`` as an event."""

from __future__ import annotations

from datetime import date, datetime, timedelta

from homeassistant.components.calendar import CalendarEntity, CalendarEvent
from homeassistant.core import HomeAssistant
from homeassistant.helpers.entity_platform import AddConfigEntryEntitiesCallback
from homeassistant.util import dt as dt_util

from .api import Deadline
from .coordinator import NoMorePaperConfigEntry, NoMorePaperCoordinator
from .entity import NoMorePaperEntity

# An appointment has a time but no length in the API: show it for an hour.
_APPOINTMENT_LENGTH = timedelta(hours=1)


def to_event(deadline: Deadline) -> CalendarEvent:
    """Map a deadline: all-day, or one hour for an appointment with a time."""
    if deadline.due_time is None:
        # CalendarEvent wants an exclusive end for all-day events.
        return CalendarEvent(
            start=deadline.due_date,
            end=deadline.due_date + timedelta(days=1),
            summary=deadline.title,
            description=deadline.link,
            uid=deadline.id,
        )
    start = datetime.combine(
        deadline.due_date, deadline.due_time, tzinfo=dt_util.get_default_time_zone()
    )
    return CalendarEvent(
        start=start,
        end=start + _APPOINTMENT_LENGTH,
        summary=deadline.title,
        description=deadline.link,
        uid=deadline.id,
    )


def _as_datetime(value: date | datetime) -> datetime:
    """Compare all-day and timed events on one scale: all-day starts at local midnight."""
    if isinstance(value, datetime):
        return value
    return datetime.combine(value, datetime.min.time(), tzinfo=dt_util.get_default_time_zone())


async def async_setup_entry(
    hass: HomeAssistant,
    entry: NoMorePaperConfigEntry,
    async_add_entities: AddConfigEntryEntitiesCallback,
) -> None:
    """Create the one calendar of a server."""
    async_add_entities([NoMorePaperCalendar(entry.runtime_data)])


class NoMorePaperCalendar(NoMorePaperEntity, CalendarEntity):
    """The household's deadlines."""

    _attr_translation_key = "deadlines"

    def __init__(self, coordinator: NoMorePaperCoordinator) -> None:
        super().__init__(coordinator, "deadlines")

    def _events(self) -> list[CalendarEvent]:
        events = [to_event(d) for d in self.coordinator.data.deadlines]
        return sorted(events, key=lambda e: _as_datetime(e.start))

    @property
    def event(self) -> CalendarEvent | None:
        """Running or next event; overdue ones are over for the calendar."""
        now = dt_util.now()
        return next((e for e in self._events() if _as_datetime(e.end) > now), None)

    async def async_get_events(
        self, hass: HomeAssistant, start_date: datetime, end_date: datetime
    ) -> list[CalendarEvent]:
        """Events that overlap the asked window."""
        return [
            e
            for e in self._events()
            if _as_datetime(e.end) > start_date and _as_datetime(e.start) < end_date
        ]
