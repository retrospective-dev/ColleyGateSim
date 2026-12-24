in vec2 vUV; layout(location=0) out vec4 o; layout(location=1) out vec4 g; uniform mat4 uInv; uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uNight,uCloud,uTime,uFade; uniform sampler2D uPanoA,uPanoB;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
void main(){
  vec4 q=uInv*vec4(vUV*2.-1.,.5,1); vec3 d=normalize(q.xyz/q.w-uEye); float y=max(d.y,0.), ov=smoothstep(.5,.95,uCloud), day=1.-uNight; g=vec4(.5,.5,.99,0.);
  float t=1.-exp(-y*2.9); vec3 c=mix(uHorizon,uZenith,pow(t,.85)); float s=dot(d,uSunDir), low=1.-smoothstep(.12,.55,uSunDir.y);
  vec3 sc=uNight>.5?vec3(.75,.80,.95):mix(vec3(1.5,.62,.25),vec3(1.4,1.28,1.05),1.-low);
  c+=sc*(1.-ov)*(.16*pow(max(s,0.),8.)*(1.+low*day)+.30*pow(max(s,0.),90.))*mix(1.,.35,uNight); c=mix(c,sc*(uNight>.5?1.:4.),(1.-ov)*smoothstep(.99955,.99972,s));
  if(uNight>.2){ vec2 p=d.xz/(d.y+.35)*60.; vec2 i=floor(p), f=fract(p)-.5; float r=h(i), z=length(f-(vec2(h(i+3.),h(i+7.))-.5)*.6); c+=step(.80,r)*uNight*(1.-uCloud)*smoothstep(0.,.25,d.y)*exp(-z*z*mix(420.,130.,h(i+9.)))*mix(vec3(.7,.8,1.),vec3(1.,.9,.75),h(i+5.))*mix(.25,1.3,pow(h(i+11.),4.)); }
  if(d.y>0.){ float az=atan(d.x,-d.z)/6.2831853+.5; vec2 u=vec2(az,pow(asin(min(d.y,1.))/1.5707963,.7)); vec4 p=mix(textureLod(uPanoA,u,0.),textureLod(uPanoB,u,0.),uFade); c=c*(1.-p.a)+p.rgb; }
  o=vec4(c,1); }
