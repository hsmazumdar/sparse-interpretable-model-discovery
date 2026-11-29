import os
import numpy as np, pandas as pd, matplotlib; matplotlib.use('Agg')
import matplotlib.pyplot as plt
from matplotlib.patches import Circle, Ellipse
from neteq import *
plt.rcParams.update({'font.size':9,'font.family':'DejaVu Sans','axes.spines.top':False,'axes.spines.right':False,
  'axes.edgecolor':'#666666','axes.labelcolor':'#191919','xtick.color':'#666666','ytick.color':'#666666'})
TC={'y=x':'#257de0','exp+':'#f47230','exp+-':'#00b894','sqrt':'#f2a600','sq':'#ee7fac'}
TN={'y=x':'linear  y=x','exp+':'sigmoid','exp+-':'centred sigmoid','sqrt':'quadratic sigmoid','sq':'square-linear  y²'}
MIX,SIG='#257de0','#f47230'
OUT=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','figures')+os.sep
d=pd.read_csv(R+'results.csv')
# ---------------- Fig 1: dense vs final net
def draw(ax,nodes,title):
    ty={0:'in',1:'in'}; src={}
    for n in nodes: ty[n['k']]=n['t']; src[n['k']]=n['src']
    depth={0:0,1:0}
    for n in nodes: depth[n['k']]=1+max(depth[s] for s in n['src'])
    out=nodes[-1]['k']; D=max(depth.values()); depth[out]=D
    cols={}
    for k,v in depth.items(): cols.setdefault(v,[]).append(k)
    pos={}
    for v,ks in cols.items():
        for i,k in enumerate(sorted(ks)): pos[k]=(v,(i-(len(ks)-1)/2))
    for n in nodes:
        for s,w in zip(n['src'],n['w']+[0]*10):
            (x0,y0),(x1,y1)=pos[s],pos[n['k']]
            ax.plot([x0,x1],[y0,y1],color='#9c9c9c',lw=0.4+1.6*min(1,abs(w)/10),zorder=1,alpha=.8)
    for k,(x,y) in pos.items():
        t=ty[k]
        if t=='in': c,lab='#ffffff','xy'[k]
        else: c,lab=TC[t],''
        ax.scatter([x],[y],s=170,c=c,edgecolors='#191919' if k in (0,1) or k==out else '#ffffff',linewidths=1.2 if k==out else 1.5,zorder=3)
        if lab: ax.text(x,y,lab,ha='center',va='center',fontsize=8,zorder=4)
    ax.text(pos[out][0],pos[out][1]-0.3,'output',ha='center',va='top',fontsize=7,color='#666666')
    ax.set_title(title,fontsize=9,loc='left'); ax.axis('off'); ax.margins(0.12)
dn=parse(R+'circle_mixed_s01/dense_equation.txt'); fn=parse(R+'circle_mixed_s01/final_equation.txt')
fig,ax=plt.subplots(1,2,figsize=(7.2,2.9),gridspec_kw={'width_ratios':[3,1.3]})
draw(ax[0],dn,'(a) trained random sparse mixed-type net: %d connections'%nconn(dn))
draw(ax[1],fn,'(b) after pruning: %d connections'%nconn(fn))
h=[plt.Line2D([],[],marker='o',ls='',color=TC[t],markersize=7,label=TN[t]) for t in TC]
fig.legend(handles=h,loc='lower center',ncol=5,frameon=False,fontsize=7.5)
fig.tight_layout(rect=(0,0.08,1,1)); fig.savefig(OUT+'fig1_net_before_after.png',dpi=300); plt.close()
# ---------------- Fig 2: decision boundaries of example pruned nets
g=np.linspace(0,1,301); X,Y=np.meshgrid(g,g)
ex=[('circle_mixed_s01','circle','(a) circle, seed 1\ntextbook form, 3 connections'),
    ('circle_mixed_s02','circle','(b) circle, seed 2\nequivalent form, 6 connections'),
    ('ellipse_mixed_s07','ellipse','(c) ellipse, seed 7\n6 connections'),
    ('ring_mixed_s10','ring','(d) ring, seed 10\n5 connections')]
fig,ax=plt.subplots(1,4,figsize=(7.4,2.5))
for a,(run,t,ttl) in zip(ax,ex):
    Z=evaluate(parse(R+run+'/final_equation.txt'),X,Y)
    a.contourf(X,Y,Z>=0.5,levels=[-.5,.5,1.5],colors=['#ffffff','#cce3fd'])
    a.contour(X,Y,Z,levels=[0.5],colors='#1757ac',linewidths=1.6)
    kw=dict(fill=False,ls='--',lw=1.1,ec='#191919')
    if t=='circle': a.add_patch(Circle((.5,.5),.3,**kw))
    if t=='ellipse': a.add_patch(Ellipse((.5,.5),.8,.4572,**kw))
    if t=='ring': a.add_patch(Circle((.5,.5),.18,**kw)); a.add_patch(Circle((.5,.5),.38,**kw))
    a.set_aspect('equal'); a.set_xlim(0,1); a.set_ylim(0,1); a.set_xticks([0,1]); a.set_yticks([0,1])
    a.set_title(ttl,fontsize=7.2,loc='left')
h=[plt.Line2D([],[],color='#1757ac',lw=1.6,label='boundary of the pruned net (output = 0.5)'),plt.Line2D([],[],color='#191919',ls='--',lw=1.1,label='true boundary')]
fig.legend(handles=h,loc='lower center',ncol=2,frameon=False,fontsize=7.5)
fig.tight_layout(rect=(0,0.09,1,1)); fig.savefig(OUT+'fig2_boundaries.png',dpi=300); plt.close()
# ---------------- Fig 3: final size mixed vs sigmoid (completed prunes only)
done=d[d.stop.isin(['converged'])|d.stop.str.startswith('drift')|d.stop.str.startswith('10')]
T=['circle','ellipse','line','xor','ring']
fig,ax=plt.subplots(1,2,figsize=(7.2,2.7),gridspec_kw={'width_ratios':[1.6,1]})
rng=np.random.default_rng(0)
for i,t in enumerate(T):
    for j,(c,col) in enumerate([('mixed',MIX),('sigmoid',SIG)]):
        v=done[(done.target==t)&(done.config==c)].conns.values
        x=i+(-.18 if j==0 else .18)
        ax[0].scatter(x+rng.uniform(-.07,.07,len(v)),v,s=9,color=col,alpha=.55,lw=0)
        if len(v): ax[0].plot([x-.13,x+.13],[np.median(v)]*2,color='#191919',lw=1.6)
ax[0].set_yscale('log'); ax[0].yaxis.set_minor_formatter(matplotlib.ticker.NullFormatter()); ax[0].set_yticks([2,3,5,10,20,50]); ax[0].set_yticklabels(['2','3','5','10','20','50'])
ax[0].set_xticks(range(5)); ax[0].set_xticklabels(T); ax[0].set_ylabel('connections after pruning')
ax[0].set_title('(a) size of the pruned net (dots: runs; bar: median)',fontsize=8.5,loc='left')
ax[0].grid(axis='y',color='#e6e6e6',lw=.6); ax[0].set_axisbelow(True)
q=[ (d[(d.target==t)&(d.config=='mixed')].quad_hidden>0).mean()*30 for t in T]
ax[1].bar(range(5),q,color=MIX,width=.6)
for i,v in enumerate(q): ax[1].text(i,v+.6,'%d/30'%round(v),ha='center',fontsize=7.5,color='#191919')
ax[1].set_xticks(range(5)); ax[1].set_xticklabels(T); ax[1].set_ylim(0,34); ax[1].set_ylabel('runs')
ax[1].set_title('(b) mixed nets keeping\na quadratic neuron',fontsize=8.5,loc='left')
h=[plt.Line2D([],[],marker='o',ls='',color=MIX,label='mixed types'),plt.Line2D([],[],marker='o',ls='',color=SIG,label='all sigmoid')]
fig.legend(handles=h,loc='lower center',ncol=2,frameon=False,fontsize=7.5)
fig.tight_layout(rect=(0,0.08,1,1)); fig.savefig(OUT+'fig3_size_types.png',dpi=300); plt.close()
# ---------------- Fig 4: C/A ratio
b=pd.read_csv(os.path.join(os.path.dirname(os.path.normpath(R)),'baselines','baselines.csv'))
fig,ax=plt.subplots(1,2,figsize=(7.2,2.4))
for a,t,tr in zip(ax,['circle','ellipse'],[1.0,3.06]):
    m=d[(d.target==t)&(d.config=='mixed')&(d.equiv==1)].fit_ratio.values
    p=b[(b.target==t)&(b.method=='polylog')].fit_ratio.values
    a.scatter(m,np.zeros_like(m)+rng.uniform(-.12,.12,len(m)),s=14,color=MIX,alpha=.7,lw=0,label='pruned mixed net (equivalent runs, n=%d)'%len(m))
    a.scatter(p,np.ones_like(p)+rng.uniform(-.12,.12,len(p)),s=14,color='#00b894',alpha=.8,lw=0,label='L1 polynomial logistic (n=%d)'%len(p))
    a.axvline(tr,color='#191919',ls='--',lw=1); a.text(tr,1.45,' true %.2f'%tr,fontsize=7.5)
    a.set_yticks([0,1]); a.set_yticklabels(['pruned net\n(%d equiv. runs)'%len(m),'polynomial\n(all %d runs)'%len(p)]); a.set_ylim(-.5,1.7)
    a.set_xlabel('fitted axis ratio C/A'); a.set_title('(%s) %s'%('ab'[t=='ellipse'],t),fontsize=8.5,loc='left')
fig.tight_layout(); fig.savefig(OUT+'fig4_ratio.png',dpi=300); plt.close()
print('ok')
