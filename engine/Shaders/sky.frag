in vec2 vUV; layout(location=0) out vec4 o; layout(location=1) out vec4 g; uniform mat4 uInv; uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uNight,uCloud,uTime;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
float cut_(float t,float x){ return smoothstep(t-.05,t+.05,x); }
// One bank of round cumulus. x: signed distance to the outline, yz: position inside the nearest puff, w: its radius.
vec4 bank(vec2 p,float N,float seed,float dens){ vec4 b=vec4(9,0,0,1); float ci=floor(p.x);
  for(int i=-2;i<=2;i++){ float c=mod(ci+float(i),N), r0=h(vec2(c,seed)); if(r0>dens) continue; vec2 o=vec2(ci+float(i)+.5+(h(vec2(c,seed+1.))-.5)*.5,h(vec2(c,seed+2.))*.35); float s=.45+.5*h(vec2(c,seed+3.));
    for(int k=0;k<6;k++){ float a=float(k), t=(a-2.5)/2.5; float r=s*(.44-.26*t*t)*(.8+.4*h(vec2(c+a*7.,seed+4.))); vec2 q=p-o-vec2(t*s*1.02,r*.55+s*.10*h(vec2(c+a*3.,seed+5.))); float d=length(q)-r; if(d<b.x) b=vec4(d,q,r); }
    vec2 q=p-o; float base=length(vec2(max(abs(q.x)-s*1.02,0.),q.y-.035))-.075; if(base<b.x) b=vec4(base,q,1.); } 
  return b; }
// Hills in layers, darkest along the brush's first touch and fading down into mist.
float ridge(vec2 d,float k,float seed){ return n(d*k+seed)*.60+n(d*k*2.3+seed*3.)*.27+n(d*k*6.1+seed)*.13; }
void main(){
  vec4 q=uInv*vec4(vUV*2.-1.,.5,1); vec3 d=normalize(q.xyz/q.w-uEye); float y=max(d.y,0.), ov=smoothstep(.5,.95,uCloud); g=vec4(.5,.5,.99,1.);
  float az=atan(d.x,-d.z)/6.2831853+.5, el=asin(clamp(d.y,-1.,1.)); vec2 dir=normalize(d.xz+1e-6);
  // one wide flat brush, loaded with thin colour and dragged across: heavy at the top, running out towards the horizon
  float drag=n(vec2(dir.x*7.+dir.y*5.,el*46.))*.55+n(vec2(dir.x*17.-dir.y*13.,el*120.))*.45, t=smoothstep(.06,.62,el*.95+(drag-.5)*.40); vec3 c=mix(uHorizon,uZenith,t*.85); c=mix(c,uHorizon,.28*cut_(.60,drag)*(1.-t));
  float s=dot(d,uSunDir); vec3 red=mix(vec3(.80,.10,.045),vec3(.95,.16,.05),smoothstep(.45,.1,uSunDir.y)); vec3 sc=uNight>.5?vec3(.90,.86,.68):red; float sr=acos(clamp(s,-1.,1.))+.0035*(n(d.xy*60.)-.5), dr=n(vec2(az*900.,el*40.));
  c=mix(c,mix(c,sc,uNight>.5?.25:.20),(1.-ov)*smoothstep(.20,.09,sr)); c=mix(c,sc,(1.-ov*.8)*(1.-smoothstep(.074,.077,sr))*mix(1.,.80,cut_(.62,dr)));
  if(uNight>.2){ vec2 p=d.xz/(d.y+.35)*34.; vec2 i=floor(p), f=fract(p)-.5; float r=h(i), z=.10+.16*h(i+9.); f=abs(f); c+=step(.93,r)*uNight*(1.-uCloud)*smoothstep(0.,.2,d.y)*smoothstep(z,z*.35,f.x+f.y+3.*min(f.x,f.y))*vec3(1.,.93,.74); }
  vec3 paper=mix(vec3(.93,.86,.68),vec3(.20,.21,.29),uNight), ink=mix(vec3(.10,.095,.10),vec3(.018,.020,.04),uNight); paper=mix(paper,uHorizon*1.05,ov*.6);
  for(int l=2;l>=0;l--){ float N=l==0?14.:l==1?20.:30., sz=N/6.2831853, seed=float(l)*13.+2.; vec2 p=vec2(az*N+uTime*(.004+.002*float(l)),(el-(l==0?.34:l==1?.19:.10))*sz); p+=(vec2(n(p*7.),n(p*7.+5.))-.5)*.05;
    vec4 b=bank(p,N,seed,mix(.26,.80,uCloud)); float aa=max(fwidth(p.y)*1.2,.002); if(abs(b.x)<8.){ float low=smoothstep(-.06,.30,p.y), press=n(p*3.1+4.), split=n(vec2(p.x*9.+p.y*16.,p.y*3.)); float in_=(1.-smoothstep(-aa,aa,b.x))*low;  // the underside melts away
      vec3 cc=mix(paper,mix(paper,uZenith,.45),.55*smoothstep(.62,.30,p.y+.22*n(p*4.))); float r=length(b.yz), an=atan(b.z,b.y)/6.2831853, sp=abs(fract(r/b.w*1.7-an)-.5); float curl=(1.-smoothstep(.030+.035*press,.030+.035*press+aa*9.,sp*b.w*.96))*step(r,b.w*.80)*step(b.w*.10,r)*step(.16,b.w)*step(b.w,.99); cc=mix(cc,ink,curl*.62*cut_(.30,split)*low);
      float wd=mix(.006,.034,press); cc=mix(cc,ink,smoothstep(-wd-aa,-wd+aa,b.x)*.86*cut_(.24,split)*low); c=mix(c,cc,in_*(l==2?.55:l==1?.8:1.)*smoothstep(.02,.10,d.y)); } }
  for(int l=2;l>=0;l--){ float hh=(l==2?.165:l==1?.115:.070)*(.30+ridge(dir,l==2?2.6:l==1?3.4:5.,float(l)*7.+3.)), under=hh-el; if(under>0.){ float top=exp(-under*(l==2?46.:60.)), dryb=n(vec2(dir.x*34.+dir.y*21.,el*90.)), v=(l==2?.30:l==1?.46:.62)*(.28+.72*top)*mix(1.,.62,cut_(.58,dryb)); c=mix(c,mix(mix(uZenith,ink,.62),ink,top*.35),v*smoothstep(-.03,.035,el)*(1.-ov*.5)); } }
  o=vec4(c,1); }
