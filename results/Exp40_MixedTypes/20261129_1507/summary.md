# Exp40 summary (2026-11-29 15:30)

| target | types | runs | pruned | ideal form | equivalent form | median conns start->end | median test acc | runs keeping a quadratic neuron |
|---|---|---|---|---|---|---|---|---|
| circle | mixed | 30 | 30 | 2/30 | 19/30 | 47 -> 7 | 0.982 | 30/30 |
| circle | sigmoid | 30 | 30 | 0/30 | 0/30 | 37 -> 13 | 0.983 | 0/30 |
| ellipse | mixed | 30 | 30 | 1/30 | 17/30 | 47 -> 7 | 0.977 | 30/30 |
| ellipse | sigmoid | 30 | 30 | 0/30 | 0/30 | 37 -> 12 | 0.980 | 0/30 |
| line | mixed | 30 | 30 | 23/30 | 23/30 | 47 -> 3 | 0.993 | 7/30 |
| line | sigmoid | 30 | 30 | 27/30 | 29/30 | 37 -> 2 | 0.990 | 0/30 |
| xor | mixed | 30 | 28 | 0/30 | 0/30 | 47 -> 10 | 0.964 | 29/30 |
| xor | sigmoid | 30 | 30 | 0/30 | 0/30 | 37 -> 14 | 0.977 | 0/30 |
| ring | mixed | 30 | 16 | 0/30 | 0/30 | 121 -> 111 | 0.935 | 30/30 |
| ring | sigmoid | 30 | 27 | 0/30 | 0/30 | 106 -> 30 | 0.970 | 0/30 |
