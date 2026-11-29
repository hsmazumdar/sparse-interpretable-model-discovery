"""Recomputes the two result tables of the paper from the saved CSV files.
   python scripts/summarise_exp40.py
Table 2: results/Exp40_MixedTypes/20261129_1507/results.csv (30 seeds per row)
Table 3: the same file (seeds 1-10) + results/Exp40_MixedTypes/baselines/baselines.csv"""
import os, math
import pandas as pd
from scipy import stats
H = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'results', 'Exp40_MixedTypes')
d = pd.read_csv(os.path.join(H, '20261129_1507', 'results.csv'))
b = pd.read_csv(os.path.join(H, 'baselines', 'baselines.csv'))
T = ['circle', 'ellipse', 'line', 'xor', 'ring']
def done(g):   # pruning loop ended normally (not refused, not untrained)
    return g[g.stop.isin(['converged']) | g.stop.str.startswith('drift') | g.stop.str.startswith('10 rounds')]
def wilson(k, n, z=1.96):
    p = k / n; den = 1 + z * z / n; c = (p + z * z / (2 * n)) / den
    h = z * math.sqrt(p * (1 - p) / n + z * z / (4 * n * n)) / den
    return max(0, c - h), min(1, c + h)
print('TABLE 2  (30 seeds per row)')
print('%-8s %-8s %7s %6s %7s %-16s %8s %5s %-18s %8s' % ('target', 'types', 'trained', 'pruned', 'before', 'after [IQR]', 'test acc', 'quad', 'equivalent (CI)', 'textbook'))
for t in T:
    for c in ['mixed', 'sigmoid']:
        g = d[(d.target == t) & (d.config == c)]; p = done(g)
        q = p.conns.quantile([.25, .75]).tolist()
        e = int(g.equiv.sum()); lo, hi = wilson(e, len(g))
        eq = '%d (%.2f-%.2f)' % (e, lo, hi) if t in ('circle', 'ellipse', 'line') else '-'
        print('%-8s %-8s %7d %6d %7g %-16s %8.3f %5d %-18s %8s' % (t, c, (g.val_acc_dense >= .95).sum(), len(p), p.conns0.median(),
              '%g [%g, %g]' % (p.conns.median(), q[0], q[1]), p.test_acc.median(), (g.quad_hidden > 0).sum(), eq,
              int(g.ideal.sum()) if t in ('circle', 'ellipse', 'line') else '-'))
print('\nPaired Wilcoxon, mixed vs sigmoid final connections (seeds where both pruned):')
for t in T:
    m = done(d[(d.target == t) & (d.config == 'mixed')]).set_index('seed').conns
    s = done(d[(d.target == t) & (d.config == 'sigmoid')]).set_index('seed').conns
    j = m.index.intersection(s.index)
    if len(j) > 5:
        print('  %-8s n=%2d  mixed smaller in %2d  p=%.2g' % (t, len(j), (m[j] < s[j]).sum(), stats.wilcoxon(m[j], s[j]).pvalue))
for t in ['circle', 'ellipse']:
    r = d[(d.target == t) & (d.config == 'mixed') & (d.equiv == 1)].fit_ratio
    print('  %s equivalent runs: median C/A %.3f, IQR %.3f-%.3f' % (t, r.median(), r.quantile(.25), r.quantile(.75)))
print('\nTABLE 3  (seeds 1-10): median test acc (all runs) / median size / equivalent forms')
d10 = d[d.seed <= 10]
rows = [('Pruned mixed network', d10[d10.config == 'mixed'], 'net'), ('Pruned all-sigmoid network', d10[d10.config == 'sigmoid'], 'net'),
        ('L1 polynomial logistic', b[b.method == 'polylog'], 'b'), ('Genetic symbolic (gplearn)', b[b.method == 'gpsr'], 'b'),
        ('Magnitude-pruned MLP', b[b.method == 'mlp'], 'b')]
for name, g, kind in rows:
    cells = []
    for t in T:
        x = g[g.target == t]
        size = done(x).conns.median() if kind == 'net' else x['size'].median()
        eq = '-' if t in ('xor', 'ring') or name.startswith('Magnitude') else str(int(x.equiv.sum()))
        cells.append('%.3f/%g/%s' % (x.test_acc.median(), size, eq))
    print('%-28s ' % name + '  '.join('%-16s' % c for c in cells))
