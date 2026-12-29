# 0007: Angular dashboard on the real API

Date: 2026-12-28. Status: accepted.

## Context
The dashboard needs an overview, a payment list and payment details, reading the API from 0006.

## Options
- Mock data first, then connect; or connect straight to the API.
- Hold filters in component fields, or in the URL.
- A state management library, or signals with one load-state type.
- Call the API cross-origin with CORS, or through the development proxy.

## Choice
- Real API calls through `PaymentsApi` and `DashboardApi`; screens never build URLs. No mock service.
- The list's filter, page and size live in the URL.
- Each screen is in one of four states: loading, loaded, not found or error.
- `proxy.conf.json` forwards `/api` in development.
- Money stays whole paise until it is formatted.

## Trade-offs
- The UI needs the API running.
- The proxy works only in development. Hosting will need CORS or rewrites, and a fallback so deep links load.
- The response interfaces are written by hand and can drift from the C# records.
- Tables show the last eight characters of ids; the full id is on hover and on the details screen.
