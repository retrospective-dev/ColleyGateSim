in vec2 vUV; out vec4 o; uniform vec3 uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uNight,uCloud,uTime;
// The whole sky's clouds, painted a strip at a time into a panorama. Colour is premultiplied by coverage.
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
uniform sampler2D uNoise; float n(vec2 p){ vec2 i=floor(p),f=p-i; f=f*f*(3.-2.*f); return textureLod(uNoise,(i+f+.5)/256.,0.).r; }
// One bank of round cumulus. x: signed distance to the outline, yz: position inside the nearest puff, w: its radius.
vec4 bank(vec2 p,float N,float seed,float dens){ vec4 b=vec4(9,0,0,1); float ci=floor(p.x);
  for(int i=-2;i<=2;i++){ float c=mod(ci+float(i),N), r0=h(vec2(c,seed)); if(r0>dens) continue; vec2 o=vec2(ci+float(i)+.5+(h(vec2(c,seed+1.))-.5)*.5,h(vec2(c,seed+2.))*.35); float s=.45+.5*h(vec2(c,seed+3.));
    for(int k=0;k<6;k++){ float a=float(k), t=(a-2.5)/2.5; float r=s*(.44-.26*t*t)*(.8+.4*h(vec2(c+a*7.,seed+4.))); vec2 q=p-o-vec2(t*s*1.02,r*.55+s*.10*h(vec2(c+a*3.,seed+5.))); float d=length(q)-r; if(d<b.x) b=vec4(d,q,r); }
    vec2 q=p-o; float base=length(vec2(max(abs(q.x)-s*1.02,0.),q.y-.035))-.075; if(base<b.x) b=vec4(base,q,1.); } 
  return b; }
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*n(p); p=p*mat2(1.62,1.18,-1.18,1.62)+7.3; a*=.5; } return s; }
// cauliflower: heaps of little domes, each with a creased edge, on top of the round banks
float dome(vec2 q){ vec2 c=floor(q); float m=1.; for(int y=-1;y<=1;y++)for(int x=-1;x<=1;x++){ vec2 g=c+vec2(x,y), o=g+.5+(vec2(h(g+.37),h(g+7.91))-.5)*.75-q; m=min(m,dot(o,o)); } return 1.-m; }
float puff(vec2 p,float N,float seed,float dens){ vec2 q=p+seed*3.; float b=bank(p,N,seed,dens).x; if(b>.30) return b; return b-.115*dome(q*4.6)-.060*dome(q*10.+3.)-.026*dome(q*23.+8.)+.120; }
vec4 clouds(float az,float el,float s,float ov,float low,vec3 sc,vec3 hi,vec3 sha,vec2 L){ vec4 r=vec4(0); float cov=smoothstep(.30,.95,uCloud);
  for(int l=2;l>=0;l--){ float N=l==0?11.:l==1?17.:28., sz=N/6.2831853, seed=float(l)*13.+2., dens=mix(l==0?.23:l==1?.46:.62,.97,cov); vec2 p=vec2(az*N+uTime*(.003+.002*float(l)),(el-(l==0?.30:l==1?.115:.022))*sz); p+=(vec2(fbm(p*2.6),fbm(p*2.6+5.))-.5)*.06;
    float b=puff(p,N,seed,dens); if(b<.05){ float fz=(fbm(p*13.)-.5)*.05, a=1.-smoothstep(-.012,.010,b+fz), u1=puff(p+L*.045,N,seed,dens), u2=puff(p+L*.15,N,seed,dens);
      float li=.55*smoothstep(-.040,.030,u1+fz)+.45*smoothstep(-.20,.02,u2); li=smoothstep(.02,.62,li+(fbm(p*7.+3.)-.5)*.30); li*=mix(.62,1.,smoothstep(-.05,.35,p.y+.12*n(p*3.)));
      vec3 cc=mix(sha,hi,li); cc=mix(cc,cc*vec3(1.12,.86,.74),low*(1.-uNight)*(1.-.6*li)); cc+=sc*(1.-ov)*(1.-uNight)*.40*pow(max(s,0.),18.)*smoothstep(-.07,.0,b);          // lit rim against the sun
      a*=smoothstep(-.01,.05,el); cc=mix(uHorizon,cc,l==2?.70:l==1?.88:1.); r=vec4(r.rgb*(1.-a)+cc*a,r.a*(1.-a)+a); } }
  return r; }
void main(){
  float az=vUV.x, el=pow(vUV.y,1./.7)*1.5707963; vec3 d=vec3(sin((az-.5)*6.2831853)*cos(el),sin(el),-cos((az-.5)*6.2831853)*cos(el));
  float s=dot(d,uSunDir), ov=smoothstep(.5,.95,uCloud), low=1.-smoothstep(.12,.55,uSunDir.y); vec3 sc=uNight>.5?vec3(.75,.80,.95):mix(vec3(1.5,.62,.25),vec3(1.4,1.28,1.05),1.-low);
  float ci=fbm(vec2(az*34.+fbm(vec2(az*16.,el*7.))*2.4+uTime*.002,el*15.)); float ca=.26*smoothstep(0.,.05,min(az,1.-az))*smoothstep(.52,.80,ci)*smoothstep(.25,.6,el)*(1.-ov)*mix(1.,.25,uNight); vec3 cc0=mix(uHorizon,vec3(1.)*(.35*uSunCol+uAmbient*.3),.7);       // high thin cirrus
  vec3 hi=mix(vec3(1.02)*(.34+.27*uSunCol),vec3(.13,.155,.24),uNight), sha=mix(mix(uHorizon,uZenith,.40)*.66+vec3(.20,.20,.22)*(.4+.24*uSunCol),vec3(.045,.06,.115),uNight); hi=mix(hi,uHorizon*1.08,ov*.75); sha=mix(sha,uHorizon*.70,ov*.75);
  float saz=atan(uSunDir.x,-uSunDir.z)/6.2831853+.5, side=clamp(sin((saz-az)*6.2831853)*2.5,-1.,1.); vec2 L=normalize(vec2(side*.55,max(uSunDir.y,.15)*1.3));
  vec4 cl=clouds(az,el,s,ov,low,sc,hi,sha,L); float seam=smoothstep(.0,.05,az); if(seam<1.) cl=mix(clouds(az+1.,el,s,ov,low,sc,hi,sha,L),cl,seam);   // the sky wraps round: melt one end into the other
  o=vec4(cc0*ca*(1.-cl.a)+cl.rgb,1.-(1.-ca)*(1.-cl.a)); }
