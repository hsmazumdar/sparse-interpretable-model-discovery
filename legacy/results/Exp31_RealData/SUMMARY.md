# Exp31: Real-data validation (Kepler's third law, Boyle's law)


## Datasets

- **Kepler (planetary orbits).** NASA Planetary Fact Sheet (Williams, D.R., NASA GSFC; https://nssdc.gsfc.nasa.gov/planetary/factsheet/). Semi-major axis (10^6 km) and orbital period (days) for Mercury to Pluto, 9 bodies, Moon excluded. Scaled to AU and years using this table's Earth values (149.6e6 km, 365.2 d). NASA material is US-government public domain; cite the fact sheet with its access date. File: data/kepler_nasa_factsheet.csv. The bodies and test pairs are the same as Exp23.
- **Boyle (gas compression).** Robert Boyle, *A Defence of the Doctrine Touching the Spring and Weight of the Air* (1662), "A Table of the Condensation of the Air". 25 rows: column A is the volume in equal spaces (48 down to 12), and column D is the total pressure in inches of Hg, transcribed from the printed fractions. Public domain (1662); cite Boyle (1662). File: data/boyle_1662.csv, which keeps the as-printed fraction column. The empirical P*V constant is 1408.1 (geometric mean over the 25 rows).
- Split construction is in scripts/exp31_data.py (commit 884b86c).

## Protocol

- Five cases. kepler_raw: P vs a. kepler_sq: P^2 vs a. kepler_log: ln P vs ln a. boyle_raw: P vs V. boyle_log: ln P vs ln V.
- 20 seeds per case. Random test hold-out: Kepler 2 of 9 bodies (RandomState(1000+seed)), Boyle 6 of 25 rows (RandomState(2000+seed)). The test split never feeds any fitting or selection step.
- The methods and settings are the same as Exp29/Exp30. HSM uses the Exp30 shorter export (E30_EXPORT=1, --tol 1e-4 --nosig 1). PySR 2.7.2, SINDy (polynomial library up to degree 3) and gplearn use the Exp29 settings.
- **Law recovered (grid):** the model's predictions on a fixed physical grid (Kepler a in 0.3–45 AU, log-spaced; Boyle V in 12–48), never at the test points, fitted as y = c*x^k. A run passes if |k - k*|/|k*| <= 0.05 and the constant is within 5% (k* = 1.5 with c* = 1 for Kepler; k* = -1 with c* = 1408.1 for Boyle).
- **Exact form:** the exported expression is symbolically the target form: c*x^1.5 (raw), c*x^3 (squared), linear with slope 1.5 (Kepler log), c/x (Boyle raw), or linear with slope -1 (Boyle log), with tolerance 5%.

## Results

![](fig_law_and_r2.png)

![](fig_size_runtime.png)

Boyle constant used for the law check: P*V = 1408.1 (geometric mean over all 25 rows).

| Case | Method | n | Median test R2 | Median test RMSE | Mean test RMSE | Law recovered (grid) | Exact form | Median exponent | Median size | Median time (s) |
|---|---|---|---|---|---|---|---|---|---|---|
| kepler_raw | hsm | 20 | 0.9882 | 3.298 | 245.1 | 1/20 | 0/20 | 1.554 | 23.0 | 0.42 |
| kepler_raw | pysr | 20 | 0.9998 | 0.4211 | 0.8204 | 18/20 | 0/20 | 1.499 | 27.0 | 15.20 |
| kepler_raw | sindy | 20 | 0.9942 | 1.894 | 29.07 | 0/20 | 0/20 | nan | 4.0 | 0.00 |
| kepler_raw | gplearn | 20 | 0.9998 | 0.11 | 1.127 | 12/20 | 3/20 | 1.509 | 6.5 | 129.75 |
| kepler_sq | hsm | 20 | 0.9975 | 714.4 | 4.331e+05 | 12/20 | 9/20 | 1.500 | 10.0 | 0.44 |
| kepler_sq | pysr | 20 | 0.9989 | 134.9 | 279.7 | 7/20 | 0/20 | 1.485 | 28.5 | 14.28 |
| kepler_sq | sindy | 20 | -1.0000 | 1531 | 9176 | 0/20 | 0/20 | 1.299 | 3.5 | 0.00 |
| kepler_sq | gplearn | 18 | 0.9987 | 438.8 | 439.7 | 0/18 | 0/18 | 1.351 | 187.5 | 226.41 |
| kepler_log | hsm | 20 | 1.0000 | 0.001225 | 0.1275 | 19/20 | 19/20 | 1.500 | 3.0 | 0.40 |
| kepler_log | pysr | 20 | 1.0000 | 0.001215 | 0.002066 | 20/20 | 0/20 | 1.498 | 26.5 | 13.53 |
| kepler_log | sindy | 20 | 1.0000 | 0.005397 | 0.004674 | 20/20 | 15/20 | 1.498 | 1.0 | 0.00 |
| kepler_log | gplearn | 20 | 1.0000 | 0.005528 | 0.01672 | 19/20 | 19/20 | 1.499 | 7.0 | 128.16 |
| boyle_raw | hsm | 20 | 0.9998 | 0.3261 | 0.5249 | 18/20 | 0/20 | -0.999 | 30.0 | 0.47 |
| boyle_raw | pysr | 20 | 0.9997 | 0.3897 | 0.4477 | 19/20 | 0/20 | -0.998 | 25.0 | 14.77 |
| boyle_raw | sindy | 20 | 0.9948 | 1.389 | 1.757 | 17/20 | 0/20 | -0.995 | 4.0 | 0.00 |
| boyle_raw | gplearn | 20 | 0.9962 | 1.141 | 3.747 | 0/20 | 1/20 | -1.000 | 232.5 | 296.52 |
| boyle_log | hsm | 20 | 0.9998 | 0.004393 | 0.004619 | 20/20 | 19/20 | -0.999 | 5.0 | 0.41 |
| boyle_log | pysr | 20 | 0.9999 | 0.003299 | 0.003447 | 20/20 | 0/20 | -0.999 | 23.0 | 13.78 |
| boyle_log | sindy | 20 | 0.9999 | 0.002905 | 0.003109 | 20/20 | 4/20 | -0.999 | 4.0 | 0.00 |
| boyle_log | gplearn | 20 | 0.9979 | 0.01406 | 0.02038 | 2/20 | 0/20 | -0.962 | 20.0 | 138.13 |

gplearn coverage: kepler_sq 18/20 (seeds 17 and 20 not run; the workers were stopped after a fixed time budget at about 170–230 s per run). All other cases have 20/20 for every method.

## Typical exported equation (median-R2 seed)

| Case | HSM | SINDy | PySR | gplearn |
|---|---|---|---|---|
| kepler_log | 1.5*x0 | 0.000635*x0^3 - 0.00258*x0^2 + 1.499*x0 + 0.0017 | x0*(1.499 - 9.3e-5*x0^2 + small sin terms) | 1.498*x0 |
| kepler_sq | 0.999*x0^3 | 0 (fit failed) | x0*(x0^2 - 1.316) + 1.801*exp(sin(x0^2 - 0.176)) - ... | x0^3 - 1.321*x0 - log(sin(...)) + ... (size about 190) |
| kepler_raw | 0.474*x0^2 - 0.0174*x0^3 + 0.000239*x0^4 | -0.00192*x0^3 + 0.189*x0^2 + 1.483*x0 - 0.609 | (x0^2*(x0 - 0.116))^0.5 + small sin terms | x0*(-0.977*x0 - 0.095)^0.5 (also exactly x0^1.5 in 3 seeds) |
| boyle_log | 7.25 - 0.999*x0 | -0.0336*x0^3 + 0.309*x0^2 - 1.935*x0 + 8.18 | -0.436*x0*log(x0) - x0/(38.86 - 5.05*exp(x0)) + 5.638 | sin(x0) + sin(sqrt(cos(x0)))^0.5 + 3.194 |
| boyle_raw | nested polynomial of size about 30 (no division unit) | -0.00345*x0^3 + 0.385*x0^2 - 15.2*x0 + 248.3 | (1408.0 + log(1 - sin(3228/x0)))/x0 - 0.148*sin(3359/x0) + 0.07 | x0*cos(log(...)) (size about 230) |

Note: HSM's boyle_log equation 7.25 - 0.999 ln V is exactly PV = 1408 with the correct constant.

## Are the laws recovered?

- **Kepler, T ∝ a^1.5 (T^2 ∝ a^3):** yes for HSM when the data are in log form (19/20 exact, slope 1.500, size 3) or squared (9/20 exact as 0.999*a^3, 12/20 on the grid). Not on raw data (1/20): with no fractional-power unit, HSM fits a polynomial in a. PySR recovers the law numerically on raw data (18/20) but never in a clean exact form. gplearn finds it exactly in 19/20 log runs and 3/20 raw runs.
- **Boyle, PV = const:** yes for HSM in log form (20/20 on the grid, 19/20 exact, slope -0.999, intercept 7.25 = ln 1408). On raw data the law holds on the grid (18/20), but the expression is a polynomial surrogate, not c/V (0/20 exact; HSM has no division unit).

## Comparison with the old HSM Kepler result (Exp23)

Exp23 (pre-merge HSM, raw a scaled by standardisation) got 0/20 power-law recovery, a mean holdout RMSE of 12.1 years, and a mean |c-1| of 27.9. With the Exp27 fixes and the Exp30 export, HSM now gets 19/20 exact on log data and 9/20 exact on squared data. On raw data it is still weak (1/20), so the improvement depends on the input transform, not on the raw fit.

## Caveats

- HSM needs the log (or squared) transform to recover Kepler. On raw Kepler it gets 1/20, against 18/20 for PySR and 12/20 for gplearn. The transform is a modelling choice the user must supply. That is standard practice in physics, but it should be stated plainly in the paper.
- HSM has no division or fractional-power units. Raw Boyle passes the grid test, but only as a polynomial surrogate.
- The datasets are tiny (9 and 25 points), and Kepler tests on only 2 bodies per seed, so test R2/RMSE are noisy. Mean RMSE is dominated by a few blow-ups; for example, HSM kepler_sq has a mean of 4.3e5 against a median of 714 because of extrapolation to Pluto.
- PySR's "0 exact" counts reflect extra small terms (sin, exp), not wrong laws. Its numeric law recovery is as good as or better than HSM's in most cases.
- gplearn on kepler_sq covers only 18/20 seeds (time cutoff). gplearn boyle_raw shows 1 exact form but 0 grid passes; this is the constant check failing, not the exponent.
- SINDy kepler_sq returned an empty (zero) model on 8 of 20 seeds (median test R2 about -1); the other seeds fit cubic polynomials, one close to a^3.
- Only one run per seed and method; no hyperparameter tuning for any method on these data.
