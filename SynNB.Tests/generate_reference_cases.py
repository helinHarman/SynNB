import json, numpy as np, warnings, sys
from scipy import stats
rng=np.random.default_rng(42)
def rmanova(m):
    n,k=m.shape; g=m.mean(); cm=m.mean(0); sm=m.mean(1)
    ssc=n*((cm-g)**2).sum(); sss=k*((sm-g)**2).sum(); sst=((m-g)**2).sum(); sse=sst-ssc-sss
    f=(ssc/(k-1))/(sse/((n-1)*(k-1))); return f, stats.f.sf(f,k-1,(n-1)*(k-1)), ssc/(ssc+sse)
cases={"wilcoxon":[],"ttest":[],"friedman":[],"anova":[]}
for i in range(240):
    n=int(rng.integers(5,40))
    kind=i%3
    if kind==0: a=rng.normal(500,80,n); b=a+rng.normal(20,40,n)            # RT, no ties
    elif kind==1: a=rng.integers(10,21,n)*5.0; b=np.clip(a+rng.integers(-3,4,n)*5.0,0,100)  # accuracy, ties+zeros
    else: a=np.round(rng.normal(80,10,n)); b=a+np.round(rng.normal(2,4,n))
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        if np.all(a==b): continue
        w=stats.wilcoxon(a,b)
        cases["wilcoxon"].append({"a":a.tolist(),"b":b.tolist(),"stat":float(w.statistic),"p":float(w.pvalue)})
        t=stats.ttest_rel(b,a)
        if np.isfinite(t.statistic):
            d=b-a; cases["ttest"].append({"a":a.tolist(),"b":b.tolist(),"t":float(t.statistic),"p":float(t.pvalue),"dz":float(d.mean()/d.std(ddof=1))})
for i in range(80):
    n=int(rng.integers(4,30)); k=[3,4][i%2]
    if i%3==0: m=rng.integers(12,21,(n,k))*5.0
    else: m=rng.normal(70,10,(n,k))+np.arange(k)*rng.normal(1,2)
    with warnings.catch_warnings():
        warnings.simplefilter("ignore")
        fr=stats.friedmanchisquare(*[m[:,j] for j in range(k)])
        if np.isfinite(fr.statistic):
            cases["friedman"].append({"m":m.tolist(),"chi2":float(fr.statistic),"p":float(fr.pvalue)})
        f,p,e=rmanova(m)
        if np.isfinite(f): cases["anova"].append({"m":m.tolist(),"f":float(f),"p":float(p),"eta":float(e)})
json.dump(cases,open(sys.argv[1],'w'))
print({k:len(v) for k,v in cases.items()})
