# The demo runs through the real backend

The public demo needs made-up data, and the cheapest way to show it would be a static frontend with bundled JSON. We run it through the real backend instead, replacing only the Fitatu and Suunto clients with made-up ones, because BodyStack is a portfolio piece for .NET work and the demo should exercise the same calculations, database and SignalR updates as the real app.

## Considered Options

- **Static frontend with bundled data**: nearly impossible to break and free to host, but it would hide the part of the project worth showing.

## Consequences

- When the server is down, the demo is down too.
