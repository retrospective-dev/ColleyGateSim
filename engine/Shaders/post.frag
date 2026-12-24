in vec2 vUV; out vec4 o; uniform sampler2D uTex,uBloom,uG,uDepth; uniform float uAmt,uExposure,uTime,uRain,uAspect,uInk,uNight; uniform vec2 uSize;
float h(vec2 p){ return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
float streak(vec2 uv,float s,float sp){ uv.x*=uAspect; uv.x+=uv.y*.06; uv*=vec2(s,s*.055); uv.y+=uTime*sp+h(vec2(floor(uv.x),3.))*9.; vec2 i=floor(uv),f=fract(uv); return step(.86,h(i))*step(abs(f.x-.5),.10)*smoothstep(0.,.3,f.y)*smoothstep(1.,.5,f.y); }
// Ink line from depth, normal and material. Reversed depth is linear across any flat surface, so its second difference is zero except at real edges.
float line(vec2 uv,vec2 t){
  float c=texture(uDepth,uv).r, l=texture(uDepth,uv-vec2(t.x,0)).r, r=texture(uDepth,uv+vec2(t.x,0)).r, u=texture(uDepth,uv+vec2(0,t.y)).r, d=texture(uDepth,uv-vec2(0,t.y)).r;
  float m=max(c,max(max(l,r),max(u,d))); if(m<=0.) return 0.; float z=.12/m, e=max(abs(l+r-2.*c),abs(u+d-2.*c))/m;
  vec4 gc=texture(uG,uv), gl=texture(uG,uv-vec2(t.x,0)), gr=texture(uG,uv+vec2(t.x,0)), gu=texture(uG,uv+vec2(0,t.y)), gd=texture(uG,uv-vec2(0,t.y)); float w=min(gc.a,min(min(gl.a,gr.a),min(gu.a,gd.a)));
  float nn=max(length(gl.xy-gr.xy),length(gu.xy-gd.xy)), ii=max(abs(gl.b-gr.b),abs(gu.b-gd.b));
  float s=smoothstep(.05,.13,e*mix(.35,1.,w))*smoothstep(.55,.75,w), k=smoothstep(.22,.42,nn)*.85*smoothstep(.8,1.,w), q=smoothstep(.02,.05,ii)*.75*smoothstep(.55,.75,w); 
  return max(s,max(k*(1.-smoothstep(35.,90.,z)),q*(1.-smoothstep(25.,70.,z)))) * mix(1.,.35,smoothstep(60.,420.,z)); }
void main(){
  vec2 px=1./uSize; float sc=uSize.y/900.; vec2 wob=(vec2(n(vUV*uSize/sc*.045),n(vUV*uSize/sc*.045+40.))-.5)*px*sc*2.4;      // the hand is never perfectly steady
  vec3 c=texture(uTex,vUV).rgb+min(texture(uBloom,vUV).rgb,vec3(.6))*.5*uAmt;
  if(uRain>0.) c=mix(c,c*.8+vec3(.18,.21,.25),uRain*.6*max(streak(vUV,70.,2.6),streak(vUV+.37,45.,2.1)));
  c*=uExposure; c=mix(c,1.-exp(-(c-.7)/.3)*.3,step(.7,c)); c=pow(clamp(c,0.,1.),vec3(1/2.2));
  c=clamp(mix(vec3(dot(c,vec3(.3,.56,.14))),c,1.08),0.,1.);
  if(uInk>0.){ float th=mix(.75,1.9,n(vUV*uSize/sc*.018+9.)); float k=line(vUV+wob,px*sc*th); k*=mix(1.,.55,smoothstep(.62,.8,n(vUV*uSize/sc*vec2(.35,.09)))); c=mix(c,mix(vec3(.10,.07,.09),vec3(.02,.02,.05),uNight),k*.93*uInk); }
  // washi paper: long fibres and a cream wash creeping in from the edges
  vec2 q=vUV*uSize/sc; float fib=n(q*vec2(.9,.12))*.5+n(q*vec2(.10,.8)+7.)*.5, gr=n(q*.55); c*=1.-.055*fib-.035*gr; vec2 e=abs(vUV-.5)*2.; float ed=max(e.x,e.y)+.10*(n(vUV*vec2(9.,6.))-.5)+.05*(n(vUV*41.)-.5); c=mix(c,mix(vec3(.95,.89,.76),vec3(.16,.17,.24),uNight),.38*smoothstep(.93,1.06,ed));
  o=vec4(c+(h(gl_FragCoord.xy)-.5)/255.,1); }
