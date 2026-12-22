# The demo is an ordinary account in the same app

The owner's real health data and the public demo live in one deployment, and the demo is simply an account whose connections return made-up data. A separate instance would isolate the real data completely, but it would double the deployments to maintain. Because of this, every query must be scoped to an account, and tests must prove that the demo account cannot read anyone else's data.

## Considered Options

- **A separate demo instance**: the strongest isolation, rejected because one person has to run both.
