in vec2 vUV; out vec4 o; uniform sampler2D uTex,uBloom,uG,uDepth; uniform float uAmt,uExposure,uTime,uRain,uAspect,uInk,uNight; uniform vec2 uSize;
// The finished picture: washes on handmade paper, then two weights of sumi ink over the top.
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
float streak(vec2 uv,float s,float sp){ uv.x*=uAspect; uv.x+=uv.y*.06; uv*=vec2(s,s*.055); uv.y+=uTime*sp+h(vec2(floor(uv.x),3.))*9.; vec2 i=floor(uv),f=fract(uv); return step(.86,h(i))*step(abs(f.x-.5),.10)*smoothstep(0.,.3,f.y)*smoothstep(1.,.5,f.y); }
float D(vec2 u){ return texture(uDepth,u).r; }
// Fine line from depth, normal and material. Reversed depth is linear across any flat surface, so its second difference is zero except at real edges.
float line(vec2 uv,vec2 t){
  float c=D(uv), l=D(uv-vec2(t.x,0)), r=D(uv+vec2(t.x,0)), u=D(uv+vec2(0,t.y)), d=D(uv-vec2(0,t.y));
  float m=max(c,max(max(l,r),max(u,d))); if(m<=0.) return 0.; float z=.12/m, e=max(abs(l+r-2.*c),abs(u+d-2.*c))/m;
  vec4 gc=texture(uG,uv), gl=texture(uG,uv-vec2(t.x,0)), gr=texture(uG,uv+vec2(t.x,0)), gu=texture(uG,uv+vec2(0,t.y)), gd=texture(uG,uv-vec2(0,t.y)); float w=min(gc.a,min(min(gl.a,gr.a),min(gu.a,gd.a)));
  float nn=max(length(gl.xy-gr.xy),length(gu.xy-gd.xy)), ii=max(abs(gl.b-gr.b),abs(gu.b-gd.b));
  float s=smoothstep(.05,.13,e*mix(.35,1.,w))*smoothstep(.55,.75,w), k=smoothstep(.22,.42,nn)*.9*smoothstep(.8,1.,w), q=smoothstep(.02,.05,ii)*.8*smoothstep(.55,.75,w);
  return max(s,max(k*(1.-smoothstep(35.,90.,z)),q*(1.-smoothstep(25.,70.,z)))) * mix(1.,.30,smoothstep(60.,420.,z)); }
// Loaded brush round whole shapes: only where one thing stands well in front of another. Specks and wires too small for it are left to the fine line. Returns strength and distance.
vec2 brush(vec2 uv,vec2 t){
  float c=D(uv), m=c, e=0., cn=0., P[8]; vec2 near=uv; vec2 a[4]=vec2[](vec2(1,0),vec2(0,1),vec2(.71,.71),vec2(.71,-.71)); for(int i=0;i<4;i++){ float p=D(uv+a[i]*t), q=D(uv-a[i]*t); P[i*2]=p; P[i*2+1]=q; if(p>m){ m=p; near=uv+a[i]*t; } if(q>m){ m=q; near=uv-a[i]*t; } e=max(e,abs(p+q-2.*c)); } for(int i=0;i<8;i++) cn+=step(.8*m,P[i]);
  if(m<=0.||cn<3.) return vec2(0,1e4); return vec2(smoothstep(.16,.30,e/m)*smoothstep(.5,.8,min(texture(uG,uv).a,texture(uG,near).a)+.25),.12/m); }
void main(){
  vec2 px=1./uSize; float sc=uSize.y/900.; vec2 q=vUV*uSize/sc; vec2 wob=(vec2(n(q*.045),n(q*.045+40.))-.5)*px*sc*3.2;
  // colour never quite meets the line
  vec2 slip=(vec2(n(q*.021+3.),n(q*.021+70.))-.5)*px*sc*5.; vec3 c=texture(uTex,vUV+slip).rgb, av=vec3(0); for(int i=0;i<6;i++){ float t=float(i)*1.0472+.4; av+=texture(uTex,vUV+slip+vec2(cos(t),sin(t))*px*sc*6.).rgb; } av/=6.;
  float edge=length(av-c); c=mix(c,av,.30*smoothstep(.55,.75,n(q*.03))); c*=1.-.24*smoothstep(.03,.22,edge);                          // pigment bleeds here and there, and gathers at the edge of a wash
  c+=min(texture(uBloom,vUV).rgb,vec3(.6))*.4*uAmt;
  if(uRain>0.) c=mix(c,c*.72+vec3(.10,.10,.11),uRain*.75*max(streak(vUV,70.,2.6),streak(vUV+.37,45.,2.1)));
  c*=uExposure; c=mix(c,1.-exp(-(c-.7)/.3)*.3,step(.7,c)); c=pow(clamp(c,0.,1.),vec3(1/2.2));
  // handmade paper: long fibres, a mottled cream ground, and bare patches in the light areas
  vec2 fq=mat2(.94,.34,-.34,.94)*q; float fib=n(fq*vec2(.55,.045)+n(q*.03)*4.)*.55+n(fq*vec2(.05,.42)+7.+n(q*.04)*5.)*.45, gr=n(q*.62), mot=n(q*.006)*.6+n(q*.021+5.)*.4, L=dot(c,vec3(.3,.56,.14)); vec3 pap=mix(vec3(.965,.925,.820),vec3(.23,.24,.33),uNight);
  c*=mix(vec3(1.,.985,.945),vec3(1.),uNight); c=mix(c,pap,(.05+.16*smoothstep(.60,.95,L)+.09*smoothstep(.45,.75,mot))*mix(1.,.45,uNight)); c*=1.-.075*(fib-.45)-.05*(gr-.5);
  if(uInk>0.){
    float dry=n(q*vec2(.42,.07))*.55+n(q*vec2(.06,.40)+11.)*.45, press=n(q*.011+21.);
    float k=line(vUV+wob,px*sc*mix(.8,2.0,press)); k*=mix(1.,.45,smoothstep(.56,.74,dry));
    vec2 b=brush(vUV+wob*1.6,px*sc*mix(1.6,5.4,press)); float far_=1.-smoothstep(12.,75.,b.y), kb=b.x*far_; kb*=smoothstep(.02,.16,kb-.75*smoothstep(.52,.80,dry)*(1.-.4*press)); // the brush runs dry and splits
    float z=min(b.y,1e3); vec3 ink=mix(mix(vec3(.075,.060,.065),vec3(.38,.36,.36),smoothstep(40.,500.,z)),vec3(.02,.02,.045),uNight); c=mix(c,ink,clamp(max(k*.90,kb*.97),0.,1.)*uInk); }
  // the painting stops short of the edge of the sheet
  vec2 e=abs(vUV-.5)*2.; float bris=n(vec2(vUV.y*90.,vUV.x*5.))*step(e.y,e.x)+n(vec2(vUV.x*140.,vUV.y*5.))*step(e.x,e.y); float ed=max(e.x,e.y)+.07*(n(vUV*vec2(9.,6.))-.5)+.055*(bris-.5); c=mix(c,pap*(1.-.08*(fib-.3)),.80*smoothstep(.965,1.02,ed));
  o=vec4(c+(h(gl_FragCoord.xy*.37)-.5)/255.,1); }
