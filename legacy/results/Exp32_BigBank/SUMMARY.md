# Exp32 Big activation bank (full 670-run SRBench pilot)
Single HSM network with a 20-30 unit-type bank, Exp30 export, same pilot tasks as Exp29/30. Scored with exp29_score.py (R2>0.999, sympy 60 s).

| set | n | accuracy % | symbolic % |
|---|---|---|---|
| all | 670 | 83.3 | 6.6 |
| polynomial | 170 | 90.6 | 25.9 |
| non-polynomial | 500 | 80.8 | 0.0 |

SymPy timeouts 432/670; median runtime 69.4 s. Compare Exp30 (full pilot): 84.5% / 19.1%, polynomial symbolic 75.3%.
Conclusion: more operators in one network cuts exact recovery (stray surviving units); confirms the 134-run subset (SUBSET_SUMMARY in Exp34).
