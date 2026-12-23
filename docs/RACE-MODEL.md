# How the race plan is worked out

The race plan estimates how much carbohydrate a runner has along a route, and where it gets low. It is an estimate from published averages, **not medical advice**. The code is in `BodyStack.Server/Domain/Races`, and the tests check it against examples from the papers.

## The steps

1. **The route** is a list of heights at even distances, at most 401 of them. For a GPX file the heights are resampled every 10 m, cleaned with a median and averaged twice over about 100 m, because raw GPS heights add climbs that are not there. A rise counts as ascent once it is more than 2 m. Without a file, half of the route goes up and half down, evenly mixed.
2. **Energy of a piece of the route** depends on its slope *i*, in J per kg and metre, above resting energy [1]:

   `155.4 i⁵ − 30.4 i⁴ − 43.3 i³ + 46.3 i² + 19.5 i + 3.6`

   It was measured on slopes from −0.45 to +0.45, and steeper ones count as the steepest measured. Resting energy of 1 kcal per kg and hour is added.
3. **An even effort** is assumed, so the time on every piece goes with its energy.
4. **Intensity** is the oxygen this takes (4.95 kcal per litre) as a share of the most the runner can use.
5. **The share of carbohydrate** comes from the respiratory exchange ratio. A regression over 99 studies [2] predicts it from the carbohydrate and fat eaten, breakfast, carbohydrate taken on the way, time, intensity, sex, age and aerobic capacity. Two equations [3] turn the ratio into grams of carbohydrate (4.15 kcal/g) and fat (9.75 kcal/g) [4].
6. **The store at the start** is the glycogen in the leg muscles and the liver:
   - Muscle glycogen after 6, 8 and 10 g of carbohydrate per kg a day was 461, 506 and 636 mmol per kg of dry muscle [5]. BodyStack uses the straight line through them, never below 209, the level after emptying the muscles and eating little carbohydrate [6].
   - 23% of muscle is dry [6], and leg muscle is 21.4% of body mass [7].
   - The liver is 2.5% of body mass and holds 270 mmol per kg [7].
   - A mmol of glycogen is **0.16214 g**. Glycogen is a chain of glucose, and each link loses a molecule of water, so it weighs less than the 0.18016 g of free glucose. The energy in step 5, 4.15 kcal/g, is that of glycogen too: 162.14 g × 4.15 kcal is 673 kcal, about what a mole of glucose gives when burned (670 kcal). With the weight of glucose it would be 748 kcal, and every plan would start with 11% more fuel than there is. Rapoport's own 88 g in a liver of 1.8 kg are grams of glucose, which is 79 g of glycogen.
7. **Gels** are spread evenly over the distance. The body uses at most 1 g a minute from them [8], and the rest waits.

The store counts as **low** when less than a tenth of it is left. This limit is BodyStack's own choice, not a published one.

## What comes from the runner's own runs

Runs of at least 3 km from the last year are used, except those with impossible numbers.

| | With enough runs | With fewer |
| --- | --- | --- |
| Energy | From 8 runs that differ enough in ascent: kcal per kilometre and per metre of ascent, by least squares. From 5: the published energy, moved up or down by the median of the runs | The published energy |
| Finish time | From 5 runs of at least 5 km. Each is turned into flat distance and scaled to the race with Riegel's formula, time × (distance ratio)^k. The suggestion goes from the best tenth of them with k = 1.06 [9] to the median with k = 1.12 [14] | No suggestion |
| What ascent costs in time | From 8 runs that differ enough in ascent, by least squares. From 5: 1 m up takes as long as 8 m on the flat for men and 10 m for women [10] | |
| Aerobic capacity | From 5 runs with a heart rate: share of heart rate reserve and of oxygen reserve go together [11], with a maximum heart rate of 208 − 0.7 × age [12] or higher if measured | A median for age and sex [13] |

Runs "differ enough" when all of this is true:

- The ascent itself has a standard deviation of at least 25% of its average. When every run has about the same ascent, a fixed amount in every run, such as a warm-up, looks like the cost of the ascent.
- The ascent per kilometre has one of at least 25% too. When ascent grows evenly with distance, the two cannot be told apart.
- The error of the ascent's coefficient is at most 30% of it.

The 25% and 30% are BodyStack's own choice. Even then the least squares are used only when both numbers are possible, see below. Otherwise the way for 5 runs is used. The screen says which one it was and for how many runs.

### What is possible

A fit can be exact and still make no sense, and a watch can record a wrong distance, ascent or energy. So these limits hold for energy and for time. They are wide on purpose, because they should stop only what no person can do. The edges are BodyStack's own choice, based on the sources.

| | Limits | Why |
| --- | --- | --- |
| Energy of a flat kilometre | 0.5 to 1.5 kcal per kg, with resting energy | The cheapest walk costs 1.64 J per kg and metre [1], which is 0.67 kcal per kg and kilometre with rest. Running costs 3.40 [1], which is about 0.9. The rest is for differences between people and for watches, most of which estimate energy poorly [17] |
| Energy of a metre of ascent | 0.001 to 0.015 kcal per kg | On gentle hills the way down gives most of it back: the polynomial of step 2 gives 0.0011 on slopes of 5%. Straight up the steepest measured slope [1] it is about 0.011. The rest is for resting energy during a slow climb and for watches |
| Pace on the flat | 150 to 1,200 seconds a kilometre | The world record over 5 km is 151 [18]. The slow end is a walk at 3 km/h |
| Time of a metre of ascent | As long as 1 to 20 m on the flat, and at most 20 seconds | On slopes of 5% a metre up costs the energy of about 1.3 m on the flat, and on the steepest about 13. Scarf found 8 to 10 [10]. A slow hiker goes up 300 m and down 500 m in an hour [19], so 19 seconds for a metre up and down again |
| Scale of the published energy | 0.5 to 1.6 | On the flat it gives about the same limits as the first row |
| Aerobic capacity | 10 to 100 ml per kg and minute | Only stops what is plainly wrong |

A single run is left out when no possible person could have made it: its pace, its energy, or an average climb steeper than 45%. When the published values are moved to match the runs, each run must also be possible by itself after its ascent is taken out, so the median or average of them always is. With fewer than 5 such runs, the published values are used, and the screen says how many runs there were.

The carbohydrate on the first plan is the average of the last four weeks, with at least 7 days of meals. Otherwise it is 5 g per kg.

### How quickly a runner tires

Nobody knows a person's own k, so the suggestion covers both values. When the race is shorter than the run, they change places, so that the range always gets wider.

- **1.06** is the exponent of Riegel's formula from 1977 [9]. It was derived from world records [14], so it is the best case. Riegel's paper of 1981 gives values from about 1.05 to 1.08, depending on age and sex [15].
- **1.12** is the median of individual exponents of British runners from amateurs to the elite, 90% of whom are between 1.10 and 1.15 [14]. Their races went from 100 m to the marathon, so it need not be exact for long races alone.

According to its abstract, a survey of 2,303 recreational runners [16] found Riegel's formula right up to the half marathon, and at least 10 minutes too fast for half of them in the marathon.

## The range

Five things are uncertain. Each is moved up and down by one standard deviation alone, and the differences are added up as squares, as for independent errors.

| Unknown | Standard deviation |
| --- | --- |
| Energy of the race | How far single runs are from the fit, at least 3%. Without a fit 7% [1] |
| Respiratory exchange ratio | 0.036, from the error and the R² values in [2], so that differences between studies are included |
| Aerobic capacity | 10%, BodyStack's own estimate |
| Muscle glycogen | 101 mmol per kg of dry muscle [5] |
| Leg muscle | 2.5% of body mass, from the range in [7] |

So the real value should be inside the range about two times out of three, if the assumptions hold.

## Assumptions and limits

- The regression [2] comes from cycling, mostly from people aged 19 to 52. Runners may use a little more fat at the same effort. After 180 minutes the ratio is held still, because few studies went on for longer.
- Below 6 g of carbohydrate per kg, the line for glycogen goes beyond what was measured.
- Glycogen is taken to follow what was eaten on the one day before. The studies had two days.
- Breakfast is taken to have 1 g of carbohydrate per kg.
- A gram in a gel counts like a gram of glycogen. That fits maltodextrin, which most gels are made of. A gram of pure sugar gives up to a tenth less.
- Only running on a firm surface is modelled. Mud, snow, heat, height above the sea, poles and stops are not.
- When age or sex is not known, 40 years and the middle between men and women are used.

## Privacy

A GPX file is read as it arrives and is never stored. Its positions are only used in memory to work out distances, and neither the database nor the log gets them. Only the distance and the heights are kept. The file may have 10 MB and 200,000 points, and document type definitions and external entities are refused.

## Sources

1. Minetti AE et al. Energy cost of walking and running at extreme uphill and downhill slopes. *J Appl Physiol* 2002;93:1039–1046. [doi:10.1152/japplphysiol.01177.2001](https://doi.org/10.1152/japplphysiol.01177.2001)
2. Rothschild JA et al. Factors influencing substrate oxidation during submaximal cycling: a modelling analysis. *Sports Med* 2022;52:2775–2795, table 2, model II. [doi:10.1007/s40279-022-01727-7](https://doi.org/10.1007/s40279-022-01727-7)
3. Jeukendrup AE, Wallis GA. Measurement of substrate oxidation during exercise by means of gas exchange measurements. *Int J Sports Med* 2005. [doi:10.1055/s-2004-830512](https://doi.org/10.1055/s-2004-830512). The coefficients were read in [4].
4. González-Haro C. *Physiol Rep* 2019;7(8):e14053. [doi:10.14814/phy2.14053](https://doi.org/10.14814/phy2.14053)
5. Jones et al. *Scand J Med Sci Sports* 2026;36:e70312. [doi:10.1111/sms.70312](https://doi.org/10.1111/sms.70312)
6. Areta JL, Hopkins WG. Skeletal muscle glycogen content at rest and during endurance exercise in humans: a meta-analysis. *Sports Med* 2018. [doi:10.1007/s40279-018-0941-1](https://doi.org/10.1007/s40279-018-0941-1)
7. Rapoport BI. Metabolic factors limiting performance in marathon runners. *PLoS Comput Biol* 2010;6(10):e1000960. [doi:10.1371/journal.pcbi.1000960](https://doi.org/10.1371/journal.pcbi.1000960)
8. Jeukendrup A. A step towards personalized sports nutrition: carbohydrate intake during exercise. *Sports Med* 2014. [PMC4008807](https://pmc.ncbi.nlm.nih.gov/articles/PMC4008807/)
9. Riegel PS. Time predicting. *Runner's World*, August 1977. **Not read in the original.** The formula, its exponent and where it comes from are as described in [14].
10. Scarf P. Route choice in mountain navigation, Naismith's rule, and the equivalence of distance and climb. *J Sports Sci* 2007. [doi:10.1080/02640410600874906](https://doi.org/10.1080/02640410600874906)
11. Swain DP et al. Relationship between % heart rate reserve and % VO2 reserve in treadmill exercise. *Med Sci Sports Exerc* 1998. [doi:10.1097/00005768-199802000-00022](https://doi.org/10.1097/00005768-199802000-00022)
12. Tanaka H et al. Age-predicted maximal heart rate revisited. *J Am Coll Cardiol* 2001. [doi:10.1016/S0735-1097(00)01054-8](https://doi.org/10.1016/S0735-1097(00)01054-8)
13. Kaminsky LA et al. Reference standards for cardiorespiratory fitness measured with cardiopulmonary exercise testing. *Mayo Clin Proc* 2015. [doi:10.1016/j.mayocp.2015.07.026](https://doi.org/10.1016/j.mayocp.2015.07.026)
14. Blythe DAJ, Király FJ. Prediction and quantification of individual athletic performance of runners. *PLoS ONE* 2016. [doi:10.1371/journal.pone.0157257](https://doi.org/10.1371/journal.pone.0157257). Read as the preprint [arXiv:1505.01147v2](https://arxiv.org/abs/1505.01147v2), finding IV.iii.
15. Riegel PS. Athletic records and human endurance. *American Scientist* 1981;69(3):285–290. **Not read in the original.** The values are as cited by Mulligan M, Adam G, Emig T, [arXiv:1807.10595](https://arxiv.org/abs/1807.10595), and in [14].
16. Vickers AJ, Vertosick EA. An empirical study of race times in recreational endurance runners. *BMC Sports Sci Med Rehabil* 2016. [doi:10.1186/s13102-016-0052-y](https://doi.org/10.1186/s13102-016-0052-y). **Only the abstract was read.**
17. Shcherbina A et al. Accuracy in wrist-worn, sensor-based measurements of heart rate and energy expenditure in a diverse cohort. *J Pers Med* 2017;7(2):3. [doi:10.3390/jpm7020003](https://doi.org/10.3390/jpm7020003). **Only the abstract was read.**
18. World Athletics. [Cheptegei's 5000m world record ratified](https://worldathletics.org/news/press-release/cheptegei-5000m-world-record-ratified): 12:35.36, on 14 August 2020.
19. DIN 33466, signposts for hiking trails. **Not read in the original.** The speeds are as [described by Bergfreunde](https://www.bergfreunde.eu/walking-time-calculator/).

[5], [6], [10], [11], [12] and [13] were not read in full either, only their abstracts, or their values as quoted by others. Two values could not be confirmed in the original: that 23% of muscle is dry [6], and the exact polynomial of Minetti [1], though a test checks it against that paper's measured costs.
