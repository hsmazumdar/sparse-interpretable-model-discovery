import re, numpy as np
import os
R=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','results','Exp40_MixedTypes','20261129_1507')+os.sep
def parse(path):
    nodes=[]
    for line in open(path):
        line=line.strip()
        if not line or '=' not in line: continue
        lhs,rhs=line.split('=',1); k=int(lhs.strip()[1:]); rhs=rhs.strip()
        if rhs.startswith('sigmoid'):
            t='sqrt' if '- 0.5)^2' in rhs else ('exp+-' if rhs.endswith('- 0.5') else 'exp+')
        else:
            t='sq' if ')^2' in rhs else 'y=x'
        src=[int(s) for s in re.findall(r'n(\d+)',rhs)]
        w=[float(m) for m in re.findall(r'(-?[\d.]+(?:E-?\d+)?)\*',rhs)]
        nodes.append(dict(k=k,t=t,src=src,w=w,expr=rhs))
    return nodes
def evaluate(nodes,X,Y):
    env={'n0':X,'n1':Y,'sigmoid':lambda z:1/(1+np.exp(-np.clip(z,-60,60)))}
    for n in nodes:
        env['n%d'%n['k']]=eval(n['expr'].replace('^','**'),{},env)
    return env['n%d'%nodes[-1]['k']]
def nconn(nodes): return sum(len(n['src']) for n in nodes)
