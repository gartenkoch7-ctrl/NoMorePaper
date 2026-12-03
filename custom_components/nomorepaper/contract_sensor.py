"""Sensors per active contract: current price, cost of the year, days to the cancellation date."""

from __future__ import annotations

from collections.abc import Callable
from dataclasses import dataclass
from datetime import date
from typing import Any

from homeassistant.components.sensor import SensorDeviceClass, SensorEntity, SensorEntityDescription
from homeassistant.const import UnitOfTime
from homeassistant.core import callback
from homeassistant.util import dt as dt_util

from .api import Contract
from .coordinator import NoMorePaperCoordinator
from .entity import NoMorePaperEntity

# The commodities that have their own names in the translations; any other falls back to "other".
KNOWN_COMMODITIES = ("electricity", "gas", "water", "districtheating")

# Price per unit (major currency) -> cent per base unit shown in Home Assistant.
_PRICE_FACTORS = {"kwh": (100.0, "ct/kWh"), "mwh": (0.1, "ct/kWh"), "m3": (100.0, "ct/m³")}


def price_in_cents(contract: Contract) -> tuple[float, str] | None:
    """The working price as cent per kWh (or per m3), or ``None`` if unknown."""
    if contract.current_price is None or contract.price_unit is None:
        return None
    factor = _PRICE_FACTORS.get(contract.price_unit.lower())
    if factor is None:
        return None
    return round(contract.current_price * factor[0], 3), factor[1]


def days_to_cancellation(contract: Contract, today: date) -> int | None:
    """Days until the last day to cancel; ``None`` if none is known or it has passed."""
    if contract.cancellation_date is None:
        return None
    days = (contract.cancellation_date - today).days
    return days if days >= 0 else None


@dataclass(frozen=True, kw_only=True)
class ContractSensorDescription(SensorEntityDescription):
    """One kind of contract sensor: its value, unit and attributes."""

    value_fn: Callable[[Contract, date], float | int | None]
    unit_fn: Callable[[Contract], str | None]
    attrs_fn: Callable[[Contract], dict[str, Any]] | None = None


CONTRACT_SENSORS: tuple[ContractSensorDescription, ...] = (
    ContractSensorDescription(
        key="price",
        value_fn=lambda c, _: p[0] if (p := price_in_cents(c)) else None,
        unit_fn=lambda c: p[1] if (p := price_in_cents(c)) else None,
    ),
    ContractSensorDescription(
        key="year_cost",
        device_class=SensorDeviceClass.MONETARY,
        suggested_display_precision=2,
        value_fn=lambda c, _: None if c.year_cost is None else round(c.year_cost, 2),
        unit_fn=lambda c: c.year_cost_currency,
        # The estimate flag tells an automation whether the figure is a projection.
        attrs_fn=lambda c: {"estimated": c.year_cost_estimated},
    ),
    ContractSensorDescription(
        key="cancellation_days",
        device_class=SensorDeviceClass.DURATION,
        value_fn=days_to_cancellation,
        unit_fn=lambda _: UnitOfTime.DAYS,
        attrs_fn=lambda c: {
            "cancellation_date": c.cancellation_date.isoformat() if c.cancellation_date else None
        },
    ),
)


def contract_sensor_key(contract_id: str, description: ContractSensorDescription) -> str:
    """The stable part of a sensor's unique id."""
    return f"contract_{contract_id}_{description.key}"


class ContractSensor(NoMorePaperEntity, SensorEntity):
    """One figure of one contract; unavailable once the contract is no longer active."""

    entity_description: ContractSensorDescription

    def __init__(
        self,
        coordinator: NoMorePaperCoordinator,
        contract: Contract,
        description: ContractSensorDescription,
    ) -> None:
        super().__init__(coordinator, contract_sensor_key(contract.id, description))
        self.entity_description = description
        self._contract_id = contract.id
        commodity = contract.commodity if contract.commodity in KNOWN_COMMODITIES else "other"
        self._attr_translation_key = f"contract_{description.key}_{commodity}"
        # The provider names the contract; it is a name of the household's own, shown on its device.
        self._attr_translation_placeholders = {"provider": contract.provider}

    @property
    def _contract(self) -> Contract | None:
        return next((c for c in self.coordinator.data.contracts if c.id == self._contract_id), None)

    @property
    def available(self) -> bool:
        """Only while the server still lists the contract as active."""
        return super().available and self._contract is not None

    @property
    def native_value(self) -> float | int | None:
        """Value of this sensor."""
        contract = self._contract
        if contract is None:
            return None
        return self.entity_description.value_fn(contract, dt_util.now().date())

    @property
    def native_unit_of_measurement(self) -> str | None:
        """Unit derived from the contract (ct/kWh, the currency, days)."""
        contract = self._contract
        return None if contract is None else self.entity_description.unit_fn(contract)

    @property
    def extra_state_attributes(self) -> dict[str, Any] | None:
        """Details for automations."""
        contract = self._contract
        if contract is None or (attrs_fn := self.entity_description.attrs_fn) is None:
            return None
        return attrs_fn(contract)


@callback
def async_track_contract_sensors(
    coordinator: NoMorePaperCoordinator,
    async_add_entities: Callable[[list[ContractSensor]], None],
) -> Callable[[], None]:
    """Add the sensors of every contract once; contracts that appear later get theirs on a poll."""
    known: set[str] = set()

    @callback
    def _add_new() -> None:
        new = [c for c in coordinator.data.contracts if c.id not in known]
        known.update(c.id for c in new)
        async_add_entities(
            [
                ContractSensor(coordinator, c, description)
                for c in new
                for description in CONTRACT_SENSORS
            ]
        )

    _add_new()
    return coordinator.async_add_listener(_add_new)
