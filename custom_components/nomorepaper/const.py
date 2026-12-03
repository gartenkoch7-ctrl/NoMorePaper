"""Constants of the NoMorePaper integration."""

from datetime import timedelta

DOMAIN = "nomorepaper"

CONF_TOKEN = "token"

# The server's integration API v1 (ADR-0028): numbers and deadlines, read-only.
API_SUMMARY_PATH = "/api/v1/summary"
API_DEADLINES_PATH = "/api/v1/deadlines"
# Prices, costs and cancellation dates of the active contracts (M6); older servers answer 404 or
# serve their web page (200, HTML).
API_CONTRACTS_PATH = "/api/v1/contracts"

# The server itself only refreshes its answers every few minutes (calendar sync, worker),
# so polling faster would only cost requests.
UPDATE_INTERVAL = timedelta(minutes=5)
REQUEST_TIMEOUT_SECONDS = 15
