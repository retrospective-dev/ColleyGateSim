in vec2 vUV; out vec4 o; uniform mat4 uInv; uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon; uniform float uNight,uCloud,uTime;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
float fbm(vec2 p){ float a=.5,s=0.; for(int i=0;i<5;i++){ s+=a*n(p); p=p*2.03+7.1; a*=.5; } return s; }
void main(){
  vec4 q=uInv*vec4(vUV*2.-1.,.5,1); vec3 d=normalize(q.xyz/q.w-uEye); float y=max(d.y,0.);
  vec3 c=mix(uHorizon,uZenith,pow(1.-exp(-y*3.2),.8)); float s=max(dot(d,uSunDir),0.);
  c+=uSunCol*(pow(s,900.)*mix(6.,1.5,uNight)+pow(s,12.)*.045);
  if(uNight>.2){ vec2 g=d.xz/(d.y+.35)*150.; float st=h(floor(g)); c+=step(.9965,st)*smoothstep(.5,.1,length(fract(g)-.5))*uNight*(1.-uCloud)*.8*smoothstep(0.,.2,d.y); }
  if(d.y>.01){ vec2 p=d.xz/(d.y+.12)*1.5+uTime*.004; float f=fbm(p+fbm(p*1.7)*.5), t=mix(.72,.18,uCloud), a=smoothstep(t,t+.28,f); float lit=smoothstep(.0,.35,f-fbm(p+uSunDir.xz*.12+.02)+.12);
    vec3 cc=mix(uHorizon*.62,uHorizon*.92+uSunCol*.17,lit); c=mix(c,cc,a*smoothstep(.01,.16,d.y)*.93); }
  o=vec4(c,1); }
