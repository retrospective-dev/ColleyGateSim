in vec2 vUV; layout(location=0) out vec4 o; layout(location=1) out vec4 g; uniform mat4 uInv; uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uNight,uCloud,uTime;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
// One bank of round cumulus. x: signed distance to the outline, yz: position inside the nearest puff, w: its radius.
vec4 bank(vec2 p,float N,float seed,float dens){ vec4 b=vec4(9,0,0,1); float ci=floor(p.x);
  for(int i=-2;i<=2;i++){ float c=mod(ci+float(i),N), r0=h(vec2(c,seed)); if(r0>dens) continue; vec2 o=vec2(ci+float(i)+.5+(h(vec2(c,seed+1.))-.5)*.5,h(vec2(c,seed+2.))*.35); float s=.45+.5*h(vec2(c,seed+3.));
    for(int k=0;k<6;k++){ float a=float(k), t=(a-2.5)/2.5; float r=s*(.44-.26*t*t)*(.8+.4*h(vec2(c+a*7.,seed+4.))); vec2 q=p-o-vec2(t*s*1.02,r*.55+s*.10*h(vec2(c+a*3.,seed+5.))); float d=length(q)-r; if(d<b.x) b=vec4(d,q,r); }
    vec2 q=p-o; float base=length(vec2(max(abs(q.x)-s*1.02,0.),q.y-.035))-.075; if(base<b.x) b=vec4(base,q,1.); } 
  return b; }
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*n(p); p=p*mat2(1.62,1.18,-1.18,1.62)+7.3; a*=.5; } return s; }
// soft cauliflower edge laid over the round banks
float puff(vec2 p,float N,float seed,float dens){ vec2 q=p*3.1+seed; float b=1.-abs(2.*n(q)-1.), c=1.-abs(2.*n(q*2.3+4.)-1.), e=1.-abs(2.*n(q*5.1+9.)-1.); return bank(p,N,seed,dens).x-.105*b-.055*c-.028*e+.085; }
vec4 clouds(float az,float el,float s,float ov,float low,vec3 sc,vec3 hi,vec3 sha,vec2 L){ vec4 r=vec4(0); float cov=smoothstep(.30,.95,uCloud);
  for(int l=2;l>=0;l--){ float N=l==0?11.:l==1?17.:28., sz=N/6.2831853, seed=float(l)*13.+2., dens=mix(l==0?.23:l==1?.46:.62,.97,cov); vec2 p=vec2(az*N+uTime*(.003+.002*float(l)),(el-(l==0?.30:l==1?.115:.022))*sz); p+=(vec2(fbm(p*2.6),fbm(p*2.6+5.))-.5)*.13;
    float b=puff(p,N,seed,dens); if(b<.05){ float fz=(fbm(p*13.)-.5)*.05, a=1.-smoothstep(-.012,.010,b+fz), u1=puff(p+L*.045,N,seed,dens), u2=puff(p+L*.15,N,seed,dens);
      float li=.55*smoothstep(-.040,.030,u1+fz)+.45*smoothstep(-.20,.02,u2); li=smoothstep(.02,.62,li+(fbm(p*7.+3.)-.5)*.30); li*=mix(.62,1.,smoothstep(-.05,.35,p.y+.12*n(p*3.)));
      vec3 cc=mix(sha,hi,li); cc=mix(cc,cc*vec3(1.12,.86,.74),low*(1.-uNight)*(1.-.6*li)); cc+=sc*(1.-ov)*(1.-uNight)*.40*pow(max(s,0.),18.)*smoothstep(-.07,.0,b);          // lit rim against the sun
      a*=smoothstep(-.01,.05,el); cc=mix(uHorizon,cc,l==2?.70:l==1?.88:1.); r=vec4(r.rgb*(1.-a)+cc*a,r.a*(1.-a)+a); } }
  return r; }
void main(){
  vec4 q=uInv*vec4(vUV*2.-1.,.5,1); vec3 d=normalize(q.xyz/q.w-uEye); float y=max(d.y,0.), ov=smoothstep(.5,.95,uCloud), day=1.-uNight; g=vec4(.5,.5,.99,0.);
  float t=1.-exp(-y*2.9); vec3 c=mix(uHorizon,uZenith,pow(t,.85)); float s=dot(d,uSunDir), low=1.-smoothstep(.12,.55,uSunDir.y);
  vec3 sc=uNight>.5?vec3(.75,.80,.95):mix(vec3(1.5,.62,.25),vec3(1.4,1.28,1.05),1.-low);
  c+=sc*(1.-ov)*(.16*pow(max(s,0.),8.)*(1.+low*day)+.30*pow(max(s,0.),90.))*mix(1.,.35,uNight); c=mix(c,sc*(uNight>.5?1.:4.),(1.-ov)*smoothstep(.99955,.99972,s));
  if(uNight>.2){ vec2 p=d.xz/(d.y+.35)*60.; vec2 i=floor(p), f=fract(p)-.5; float r=h(i), z=length(f-(vec2(h(i+3.),h(i+7.))-.5)*.6); c+=step(.80,r)*uNight*(1.-uCloud)*smoothstep(0.,.25,d.y)*exp(-z*z*mix(420.,130.,h(i+9.)))*mix(vec3(.7,.8,1.),vec3(1.,.9,.75),h(i+5.))*mix(.25,1.3,pow(h(i+11.),4.)); }
  float az=atan(d.x,-d.z)/6.2831853+.5, el=asin(clamp(d.y,-1.,1.));
  float ci=fbm(vec2(az*34.+fbm(vec2(az*16.,el*7.))*2.4+uTime*.002,el*15.)); c=mix(c,mix(uHorizon,vec3(1.)*(.35*uSunCol+uAmbient*.3),.7),.26*smoothstep(0.,.05,min(az,1.-az))*smoothstep(.52,.80,ci)*smoothstep(.25,.6,el)*(1.-ov)*mix(1.,.25,uNight));       // high thin cirrus
  vec3 hi=mix(vec3(1.02)*(.34+.27*uSunCol),vec3(.13,.155,.24),uNight), sha=mix(mix(uHorizon,uZenith,.40)*.66+vec3(.20,.20,.22)*(.4+.24*uSunCol),vec3(.045,.06,.115),uNight); hi=mix(hi,uHorizon*1.08,ov*.75); sha=mix(sha,uHorizon*.70,ov*.75);
  float saz=atan(uSunDir.x,-uSunDir.z)/6.2831853+.5, side=clamp(sin((saz-az)*6.2831853)*2.5,-1.,1.); vec2 L=normalize(vec2(side*.55,max(uSunDir.y,.15)*1.3));
  vec4 cl=clouds(az,el,s,ov,low,sc,hi,sha,L); float seam=smoothstep(.0,.05,az); if(seam<1.) cl=mix(clouds(az+1.,el,s,ov,low,sc,hi,sha,L),cl,seam);   // the sky wraps round: melt one end into the other
  o=vec4(c*(1.-cl.a)+cl.rgb,1); }
