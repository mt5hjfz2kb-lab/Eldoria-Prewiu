# PR #198 reconciliation after the Valoria art migration

- Tested the ranking candidate from `c9aa6957790856eaa249fe2d421d70c79eb4c083` using canonical Domain and LocalGateway from post-art Main `d019204629dbf6dc81beba0fe5cd8a86b7135594`.
- .NET 8.0.419: 136 domain assertions; 23 canonical integration assertions on a disposable copy with features disabled; 30 on a disposable copy with both Main reward and daily-treasure feature paths enabled.
- Migration keeps wallet balances and existing daily reward state. A direct resource return updates the authoritative wallet only once. A combat return creates one packet, does not add gathering credit, and is not reissued on reload. No fabricated historical ranking receipts.
- This change does not install the migration in the canonical game: the integration harness still patches a disposable copy only. PlayerState, LocalGateway, HUD, Unity scenes and Valoria art are untouched by this delta. Real Unity/HUD interaction, deployment of an authenticated game backend, and private player review remain open.
- Next: use the existing shared-file ownership procedure for the additive save/HUD wiring. Do not activate online ranking, public listings or rewards against a telemetry-only service. Leave all categories unavailable without the real authenticated provider.
