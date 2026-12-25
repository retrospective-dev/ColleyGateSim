in vec2 vUV; out vec4 o; uniform sampler2D uTex,uBloom,uG,uDepth; uniform float uAmt,uExposure,uTime,uRain,uAspect,uInk,uNight,uRush; uniform vec2 uSize; uniform int uLook,uFrame;
// The finished picture: warm and bright, soft in the corners, and no outlines.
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
  vec2 px=1./uSize; float sc=uSize.y/900.; vec2 q=vUV*uSize/sc; vec2 wob=(vec2(n(q*.03),n(q*.03+40.))-.5)*px*sc*.9;
  vec3 c=texture(uTex,vUV).rgb+min(texture(uBloom,vUV).rgb,vec3(.8))*.80*uAmt;
  if(uRain>0.) c=mix(c,c*.8+vec3(.18,.21,.25),uRain*.6*max(streak(vUV,70.,2.6),streak(vUV+.37,45.,2.1)));
  { // soft darkness where things meet, as if it had been painted into the corners
    float c0=D(vUV); if(c0>0.){ float z=.12/c0, R=clamp(.42/z*uSize.y*.9,3.*sc,46.*sc), oc=0.; float an=fract(52.9829189*fract(dot(gl_FragCoord.xy,vec2(.06711056,.00583715)))); for(int i=0;i<8;i++){ float t=(an+float(i))*.3927, rr=R*(.25+.75*fract(float(i)*.618+an*.35)); vec2 k=vec2(cos(t),sin(t))*rr*px; float a=D(vUV+k), b=D(vUV-k), m=max(a,b)/c0; oc+=clamp((a+b-2.*c0)/c0*z*1.15,0.,1.)*(1.-smoothstep(1.+.35/z,1.+1.1/z,m)); }
      c*=mix(vec3(1.),vec3(.52,.44,.60),clamp(oc/8.*1.8,0.,.80)*(1.-smoothstep(45.,120.,z))); } }
  c*=uExposure; c=mix(c,1.-exp(-(c-.7)/.3)*.3,step(.7,c)); c=pow(clamp(c,0.,1.),vec3(1/2.2));
  c=clamp(mix(vec3(dot(c,vec3(.3,.56,.14))),c,1.20)*vec3(1.035,1.0,.965)+vec3(.006,.0,.014),0.,1.); c=mix(c,c*c*(3.-2.*c),.22); { vec2 vg=vUV-.5; c*=1.-.28*dot(vg,vg); }   // warm lights, violet darks
  if(uRush>0.){ // soft streaks of wind at the edge of the frame
    vec2 d=(vUV-vec2(.5,.52))*vec2(uAspect,1.); float r=length(d), a=atan(d.y,d.x)*26., t=floor(uTime*14.), id=floor(a), g=h(vec2(id,t)), s=abs(fract(a)-.5), r0=mix(.78,.50,uRush)+.30*h(vec2(id+7.,t)); float w=.42*smoothstep(r0,r0+.35,r); c=mix(c,vec3(1.),step(.55,g)*(1.-smoothstep(0.,max(w,.001),s))*step(.001,w)*min(uRush*2.,1.)*.26); }
  float g=dot(c,vec3(.3,.56,.14)); // photo mode
  if(uLook==1) c=vec3(smoothstep(.04,.96,g)); else if(uLook==2) c=mix(vec3(.16,.09,.05),vec3(1.,.91,.72),pow(g,.9))*(1.-.35*dot(vUV-.5,vUV-.5)*2.); else if(uLook==4) c=clamp(c*vec3(1.13,1.02,.80)+vec3(.05,.02,0.),0.,1.); else if(uLook==5) c=mix(vec3(g),c,.62)*vec3(.88,.99,1.16);
  else if(uLook==3){ vec2 r=mat2(.866,.5,-.5,.866)*q/5.5, f=fract(r)-.5; float dt=smoothstep(.12,-.12,length(f)-.68*sqrt(1.-smoothstep(.05,.95,g))); c=mix(floor(c*4.+.5)/4.,c,.35); c=mix(mix(c,vec3(1.,.97,.88),.22),c*.62,dt); }
  if(uFrame==1){ float b=min(min(gl_FragCoord.x,uSize.x-gl_FragCoord.x),min(gl_FragCoord.y,uSize.y-gl_FragCoord.y))/sc; if(b<26.) c=vec3(.985,.97,.93); else if(b<29.) c=vec3(.05,.04,.06); }
  o=vec4(c+(h(gl_FragCoord.xy*.37)-.5)/255.,1); }
