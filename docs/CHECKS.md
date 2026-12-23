# Checks

The Check page answers two kinds of questions from a person's own data. This page says how, what is assumed, and what the answers cannot tell. The calculations are in `BodyStack.Server/Domain/Checks` and `Domain/Statistics`, with tests on examples whose answers are known.

## Does this change my nights?

The question is made of one cause and one effect. Nights after a day with the cause are compared with all other nights of the last 365 days.

| Cause | What counts on the day before the night |
| --- | --- |
| A deficit over 500 kcal | The day is complete, and its balance is below −500 kcal |
| A workout past 19:00 | A workout ended after 19:00, on the clock where it took place |
| A hard workout | A workout with a load at least that of the hardest quarter of the person's own workouts of the last 12 months |
| A long run | A run of at least 15 km |
| A nap | The watch recorded a nap |

The effects are average HRV, the lowest heart rate, deep sleep and the length of sleep, all as the watch recorded them.

There is no question about a large or late dinner. Fitatu gives the slot a meal was put in, not when it was eaten.

**Hard** has no fixed limit, because what is hard for one person is easy for another. The load is the training stress score, which considers both length and effort. When more workouts have calories than a stress score, calories stand in for it. The screen shows the person's own limit.

A night is left out, and counted on the screen, when it was not recorded, when the value in question is missing, or when it is not known whether the day before had the cause.

### The three answers

- **Too few nights**: one of the groups has fewer than 20.
- **Yes**: the difference between the averages is larger than its margin. The screen shows the size and the likely range.
- **No visible difference**: the range includes zero. That is not proof that there is none.

### How the margin is worked out

1. **Groups of unequal size and spread.** Welch's comparison does not assume that the groups are alike (Welch 1947), with the Welch–Satterthwaite degrees of freedom.
2. **Neighbouring nights are alike.** A bad week gives seven low nights, but not seven separate facts. The variance therefore includes how nights up to 7 days apart move together (Newey and West 1987, with Bartlett weights). Days are counted in the calendar, so a missing night stays a gap (Datta and Du 2012). The margin is never smaller than it would be for unrelated nights.
3. **Many questions.** There are 20, and with 95% confidence each, about one would answer "yes" by chance. Each is therefore held to 99.75%, so that all 20 together have about a 5% chance of even one false "yes" (Bonferroni). That holds when the days in question are spread over the year.

**When such days come in long phases, the chance is higher.** A diet of four weeks is only a few separate facts, however many nights it has, and looking 7 days around each night does not see that. In simulations without any real effect, at least one of the 20 answers was a false "yes" in:

| How the days in question fall | Years with a false "yes" |
| --- | --- |
| Scattered over the year | 3 to 4% |
| In rows of a few days, each night related to the one before | 7 to 10% |
| Four-week phases of a diet, and values that drift over weeks | up to about 15% |

Almost all of the last row comes from the questions about a deficit. Looking further around each night is no way out: it helped long phases only a little, and made short rows worse. So a "yes" about something done in long phases deserves more doubt than one about scattered days.

**A small effect looks larger than it is.** It gets a "yes" only in the years when chance happened to make it large. In simulations, small effects that got a "yes" were shown about 1.7 times too large on average. The likely range still held the true size.

A test draws 2,000 made-up years without any relation, once with unrelated nights and once with nights that take over much of the one before. Where 5% false answers are promised, it accepts from 2% to 8.5%. The 5% is therefore approximate. Another test repeats the diet phases, and checks that the share of false answers stays near what is written here.

### What it cannot tell

It finds a relation, not a cause. Long runs may come on Sundays, and so may long nights. Nobody assigned the days at random, and the app does not know about alcohol, illness or stress.

## Does the watch show too much?

Over 3, 8, 12 or 16 weeks:

```text
burned by the body = average eaten − 7,700 kcal × change of weight a day
excess             = burned by the watch / burned by the body − 1
```

The change of weight is the slope of a straight line through all weights of the period. Only complete days count towards the averages.

**7,700 kcal in a kilogram** is the common rule of 3,500 kcal in a pound, about 32.2 MJ in a kilogram. Hall (2008) shows that it fits average fat loss, and that it is too high for people with little fat, whose weight changes more by muscle and water. It is therefore treated as uncertain by 15%, which is our own estimate. The slope being close to zero makes this matter little.

### The uncertainty

It is the 95% range, and it adds up:

- the day-to-day scatter of **eaten energy**, in full, because entries are never exact even when no day is missing
- the **slope of the weight**, with neighbouring days allowed to be alike, as water comes and goes over several days
- the **energy in a kilogram**
- **days without data**, which could have been different from the others: their share of the scatter of the watch, besides leaving fewer days of food

An uncertainty over 5 percentage points says nothing useful about a watch, so there is no result then.

**Only 12 weeks or more are reliable, and shorter periods get no result.** Over 8 weeks the uncertainty is rarely that small, and when it is, it was often underestimated by luck. In simulated people whose data varied much from day to day, the range of the 8-week results that would have been shown held the true error of the watch in only about 84% of cases, instead of 95%. From 12 weeks it did in at least 97% of cases, also with a fifth of the days missing. A test repeats this. The shorter periods stay on the screen for their chart.

There is no result either with fewer than two weights a week, when the weights span less than two thirds of the period, or when fewer than half the days are complete.

### What it cannot tell

Food that is never entered looks exactly like a watch that shows too much. So does water leaving the body, above all in a short period. **Days that were not logged count as average days.** If more was eaten on them, the watch looks as if it shows too much. This cannot be worked out from the data: when one day in five was missing, and each of those had 500 kcal more, simulations called a perfect watch wrong in about a quarter of cases, even over 16 weeks.

The screen says both next to every result.

The correction moves one line in one chart. No other number in the app is ever corrected with it.

## Sources

- B. L. Welch (1947), *The generalization of "Student's" problem when several different population variances are involved*, Biometrika 34.
- W. K. Newey and K. D. West (1987), *A simple, positive semi-definite, heteroskedasticity and autocorrelation consistent covariance matrix*, Econometrica 55.
- D. D. Datta and W. Du (2012), [*Nonparametric HAC estimation for time series data with missing observations*](https://www.federalreserve.gov/pubs/ifdp/2012/1060/default.htm), Federal Reserve IFDP 1060.
- K. D. Hall (2008), [*What is the required energy deficit per unit weight loss?*](https://pmc.ncbi.nlm.nih.gov/articles/PMC2376744), International Journal of Obesity 32.
