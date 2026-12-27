# 0005: Two-step capture, confirmed release and reconciliation

Date: 2026-12-27. Status: accepted. Extends 0004.

## Context
A partial capture leaves a hold to release, and a provider can time out, answer late, repeat itself or contradict itself.

## Options
- More payment statuses, or a separate release status.
- One `Capture` call, or record the attempt before calling the provider.
- A list of references, or a small record per attempt.
- On a late success for an old release attempt: ignore it, or accept it.
- On contradictory capture reports: throw them away, or record them and block.

## Choice
- `ReleaseStatus` is separate from `PaymentStatus`. Money is released only on confirmation, including after `Void` and an authorized `Fail`.
- `StartCapture` then `ConfirmCapture` or `RejectCapture`. `CaptureAttempt` and `ReleaseAttempt` keep history.
- A release success from any reference we issued counts. A refusal changes status only for the current attempt.
- A disputed or wrong-amount capture report is recorded and sets `CaptureNeedsReconciliation`, which blocks capture, `Void` and `Fail`. Leaving it needs a `ProviderLookup`, after confirmed reversal of any extra capture.
- A wrong-amount release confirmation throws.

## Trade-offs
- More state and methods than a single capture call.
- The domain checks a `ProviderLookup` for consistency but cannot prove the provider was called.
- A wrong "definite refusal" can still lead to two captures. It is detected and recorded, not prevented.
- One verified amount that differs from the request can be accepted through reconciliation.
- Partial reversals are not supported; they stay blocked for manual review.
- Not built yet: provider integration, persistence, version checks, outbox, ledger.
