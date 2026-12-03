"""Config flow: server address + API token; reauth when the token is revoked."""

from __future__ import annotations

from collections.abc import Mapping
from typing import Any

import voluptuous as vol
from homeassistant.config_entries import ConfigFlow, ConfigFlowResult
from homeassistant.const import CONF_URL
from homeassistant.helpers.aiohttp_client import async_get_clientsession

from .api import (
    NoMorePaperAuthError,
    NoMorePaperClient,
    NoMorePaperConnectionError,
    NoMorePaperError,
    normalize_base_url,
)
from .const import CONF_TOKEN, DOMAIN


class NoMorePaperConfigFlow(ConfigFlow, domain=DOMAIN):
    """Asks for the address and the token and proves both with ``GET /api/v1/summary``."""

    VERSION = 1

    async def async_step_user(self, user_input: dict[str, Any] | None = None) -> ConfigFlowResult:
        """First step: address and token."""
        errors: dict[str, str] = {}
        if user_input is not None:
            try:
                url = normalize_base_url(user_input[CONF_URL])
            except ValueError:
                errors[CONF_URL] = "invalid_url"
            else:
                token = user_input[CONF_TOKEN].strip()
                if error := await self._async_check(url, token):
                    errors["base"] = error
                else:
                    await self.async_set_unique_id(url)
                    self._abort_if_unique_id_configured()
                    return self.async_create_entry(
                        title="NoMorePaper", data={CONF_URL: url, CONF_TOKEN: token}
                    )

        schema = vol.Schema(
            {
                vol.Required(CONF_URL, default=(user_input or {}).get(CONF_URL, "https://")): str,
                vol.Required(CONF_TOKEN): str,
            }
        )
        return self.async_show_form(step_id="user", data_schema=schema, errors=errors)

    async def async_step_reauth(self, entry_data: Mapping[str, Any]) -> ConfigFlowResult:
        """The coordinator saw a 401: ask for a new token."""
        return await self.async_step_reauth_confirm()

    async def async_step_reauth_confirm(
        self, user_input: dict[str, Any] | None = None
    ) -> ConfigFlowResult:
        """Take the new token and check it against the stored address."""
        errors: dict[str, str] = {}
        entry = self._get_reauth_entry()
        if user_input is not None:
            token = user_input[CONF_TOKEN].strip()
            if error := await self._async_check(entry.data[CONF_URL], token):
                errors["base"] = error
            else:
                return self.async_update_reload_and_abort(entry, data_updates={CONF_TOKEN: token})

        return self.async_show_form(
            step_id="reauth_confirm",
            data_schema=vol.Schema({vol.Required(CONF_TOKEN): str}),
            description_placeholders={"url": entry.data[CONF_URL]},
            errors=errors,
        )

    async def _async_check(self, url: str, token: str) -> str | None:
        """Return the error key, or ``None`` if the server accepts the token."""
        client = NoMorePaperClient(async_get_clientsession(self.hass), url, token)
        try:
            await client.async_get_summary()
        except NoMorePaperAuthError:
            return "invalid_auth"
        except NoMorePaperConnectionError:
            return "cannot_connect"
        except NoMorePaperError:
            # Reachable, but not a NoMorePaper API v1 (wrong address, proxy page).
            return "invalid_response"
        return None
