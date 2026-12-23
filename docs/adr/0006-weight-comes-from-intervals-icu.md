# Weight comes from intervals.icu, and one's own entry wins

Judging the watch takes a weight every few days, and people do not type those in for long. Scales and their apps can already send weight to intervals.icu, which has a documented API with a personal key. So it is a third **Connection**. Entering a weight by hand and reading a CSV file stay for everyone else.

The key opens the whole intervals.icu account, and there is no key with fewer rights. The app therefore asks only for the fields it uses, and never writes there. At first that was the date and the weight. [ADR 0008](0008-intervals-icu-stands-in-for-fitatu-and-suunto.md) added the rest.

## Consequences

- intervals.icu repeats the last weight on days without one, and marks it with `tempWeight`. Those are skipped, because a repeated weight would look like a very steady one. A record without the mark is taken as measured.
- A day can hold a weight of the person's own and a fetched one. Their own is shown, and the fetched one is there again once it is deleted.
- Disconnecting deletes the key and everything fetched with it. The person's own stay.
- The whole history is fetched once, when connecting. After that, opening a page that needs it asks for the days since the last fetch and the 30 before it, at most once an hour. A correction further back only arrives by connecting again.
- When intervals.icu asks to wait, both the page and the button wait. When it is down, the page shows the weights it already has.
