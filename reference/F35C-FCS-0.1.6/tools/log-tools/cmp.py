import pandas as pd, numpy as np, warnings, sys; warnings.simplefilter('ignore')
b=pd.read_csv(sys.argv[1]); t0,t1,dt=float(sys.argv[2]),float(sys.argv[3]),float(sys.argv[4])
print('     t | game: alpha  beta     p     r   nz   sL   sR | bench: alpha  beta     p     r   nz   sL   sR | pCmd    sp   sr')
for t in np.arange(t0,t1,dt):
    s=b.iloc[(b.t-t).abs().values.argmin()]
    print(f"{t:6.1f} | {s.alpha_g:6.1f} {s.beta_g:5.1f} {s.p_g:5.0f} {s.r_g:5.0f} {s.nz_g:4.1f} {s.stabL_g:4.0f} {s.stabR_g:4.0f} | {s.alpha_b:6.1f} {s.beta_b:5.1f} {s.p_b:5.0f} {s.r_b:5.0f} {s.nz_b:4.1f} {s.stabL_b:4.0f} {s.stabR_b:4.0f} | {s.pCmd:5.0f} {s.sp:5.2f} {s.sr:5.2f}")
print('beta rms err',np.sqrt(np.mean((b.beta_b-b.beta_g)**2)).round(2),'alpha rms err',np.sqrt(np.mean((b.alpha_b-b.alpha_g)**2)).round(2),'peak |beta| game',b.beta_g.abs().max().round(1),'bench',b.beta_b.abs().max().round(1))
