in vec2 vUV; layout(location=0) out vec4 o; layout(location=1) out vec4 g; uniform mat4 uInv; uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uNight,uCloud,uTime;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
// One bank of round cumulus. x: signed distance to the outline, yz: position inside the nearest puff, w: its radius.
vec4 bank(vec2 p,float N,float seed,float dens){ vec4 b=vec4(9,0,0,1); float ci=floor(p.x);
  for(int i=-2;i<=2;i++){ float c=mod(ci+float(i),N), r0=h(vec2(c,seed)); if(r0>dens) continue; vec2 o=vec2(ci+float(i)+.5+(h(vec2(c,seed+1.))-.5)*.5,h(vec2(c,seed+2.))*.35); float s=.45+.5*h(vec2(c,seed+3.)); if(abs(p.x-o.x)>s*1.75+.3) continue;
    for(int k=0;k<6;k++){ float a=float(k), t=(a-2.5)/2.5; float r=s*(.44-.26*t*t)*(.8+.4*h(vec2(c+a*7.,seed+4.))); vec2 q=p-o-vec2(t*s*1.02,r*.55+s*.10*h(vec2(c+a*3.,seed+5.))); float d=length(q)-r; if(d<b.x) b=vec4(d,q,r); }
    vec2 q=p-o; float base=length(vec2(max(abs(q.x)-s*1.02,0.),q.y-.035))-.075; if(base<b.x) b=vec4(base,q,1.); } 
  return b; }
void main(){
  vec4 q=uInv*vec4(vUV*2.-1.,.5,1); vec3 d=normalize(q.xyz/q.w-uEye); float y=max(d.y,0.), ov=smoothstep(.5,.95,uCloud); g=vec4(.5,.5,.99,1.);
  float t=pow(1.-exp(-y*3.2),.8); vec3 c=mix(uHorizon,uZenith,t);
  float s=dot(d,uSunDir); vec3 sc=uNight>.5?vec3(.95,.95,.80):mix(vec3(1.35,.42,.18),vec3(1.5,1.4,1.0),smoothstep(.1,.45,uSunDir.y)); // flat disc and a painted halo
  c=mix(c,sc,(1.-ov)*(.34*pow(max(s,0.),14.)+.45*pow(max(s,0.),160.))); c=mix(c,sc,(1.-ov)*smoothstep(.9958,.9962,s));
  if(uNight>.2){ vec2 p=d.xz/(d.y+.35)*34.; vec2 i=floor(p), f=fract(p)-.5; float r=h(i), z=.10+.16*h(i+9.); f=abs(f); c+=step(.93,r)*uNight*(1.-uCloud)*smoothstep(0.,.2,d.y)*smoothstep(z,z*.35,f.x+f.y+3.*min(f.x,f.y))*vec3(1.,.96,.8); }
  float az=atan(d.x,-d.z)/6.2831853+.5, el=asin(clamp(d.y,-1.,1.)); vec3 lit=mix(vec3(1.02,1.0,.94)*(.25+.24*uSunCol+uAmbient*.12),vec3(.15,.18,.30),uNight), shade=mix(lit*vec3(.66,.78,.92),vec3(.09,.115,.21),uNight); lit=mix(lit,uHorizon*1.12,ov*.7); shade=mix(shade,uHorizon*.8,ov*.7);
  vec3 over=vec3(0); float left=1.; for(int l=0;l<3&&left>.003;l++){ float N=l==0?14.:l==1?20.:30., sz=N/6.2831853, seed=float(l)*13.+2.; vec2 p=vec2(az*N+uTime*(.004+.002*float(l)),(el-(l==0?.30:l==1?.15:.045))*sz); p+=(vec2(n(p*7.),n(p*7.+5.))-.5)*.035;
    if(p.y<-.75||p.y>2.3) continue; vec4 b=bank(p,N,seed,mix(.42,.95,uCloud)); b.x+=(n(p*11.)-.5)*.05+(n(p*27.)-.5)*.02; float aa=max(fwidth(p.y)*1.2,.030); float in_=1.-smoothstep(-aa,aa,b.x); if(in_>0.){ vec4 u=bank(p+vec2(.03,.11),N,seed,mix(.42,.95,uCloud)); float top=smoothstep(-.02-aa,-.02+aa,u.x); vec3 cc=mix(shade,lit,max(top,smoothstep(.30,.34,p.y+.10*n(p*5.))));
      vec2 e=b.yz/b.w; float ball_=clamp(.5+.55*e.y+.25*e.x*sign(uSunDir.x)*-1.,0.,1.); cc=mix(shade*vec3(1.0,.96,1.05),lit*1.06,smoothstep(.10,.80,ball_*.46+.54*smoothstep(-.05,.95,p.y)+.16*(n(p*9.)-.5))); cc=mix(cc,lit*1.15,.5*smoothstep(-.10,.0,b.x)*step(b.w,.99)*smoothstep(.2,.9,e.y));
      float k_=in_*smoothstep(-.01,.05,d.y); over+=left*k_*mix(uHorizon,cc,l==2?.72:l==1?.88:1.); left*=1.-k_; } }
  c=c*left+over;
  float wsp=n(vec2(az*60.+n(vec2(az*20.,el*9.))*2.,el*26.)); c=mix(c,lit,.5*smoothstep(.70,.73,wsp)*smoothstep(.55,.75,el)*(1.-smoothstep(1.2,1.4,el))*(1.-ov));
  o=vec4(c,1); }
