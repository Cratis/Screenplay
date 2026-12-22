<!-- Copyright (c) Cratis. All rights reserved.
Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Platform preset

Use `platform standard` to record the standard realization profile. The compiler checks that the application explicitly declares an [`agents`](agents.md) block with `tokens personal`. It does not add authentication providers, onboarding, or agent operations. Only the operations you list are exposed, and their existing authorization still applies.

```screenplay
platform standard

agents
  tokens personal
```

Place the declaration at the application root with no colon or indented body. It is optional and may appear only once across the root document and its imported application-root files. The `agents` block can be in a different application-root file. See [Invoicing](../../Samples/Invoicing/invoicing.play) for a complete example.

`platform standard-oauth` is reserved and rejected until OAuth agent tokens are supported. The marker is not part of the executable semantic model (ESM), and it does not change the application's executable behavior. [Cratis/Stage#989](https://github.com/Cratis/Stage/issues/989) tracks rendering the profile.
