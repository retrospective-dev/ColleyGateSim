in vec2 vUV; out vec4 o; uniform sampler2D uTex,uBloom,uG,uDepth; uniform float uAmt,uExposure,uTime,uRain,uAspect,uInk,uNight,uSharp; uniform vec2 uSize;
// The finished picture: camera glow, hairline ink and a film grade.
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
// Soft contact shade: a point that lies deeper than the average of two points either side of it sits in a corner.
float contact(vec2 uv){ float c=D(uv); if(c<=0.) return 0.; float z=.12/c; if(z>45.) return 0.; float s=0.;
  for(int i=0;i<12;i++){ float a=float(i)*.2618+.13, r=(i%3==0?.09:i%3==1?.20:.36); vec2 d=vec2(cos(a),sin(a))*clamp(r*.9/z,2./uSize.y,.16); d.x/=uAspect; float p=D(uv+d), q=D(uv-d), m=(p+q)*.5/c-1.; s+=(1.-smoothstep(.12,.45,abs(p-q)/c))*smoothstep(.0,.06,m)*(1.-smoothstep(.10,.40,m)); }
  return s/12.*(1.-smoothstep(25.,45.,z)); }
void main(){
  vec2 px=1./uSize; float sc=uSize.y/900.; vec2 q=vUV*uSize/sc;
  vec3 c=texture(uTex,vUV).rgb; if(uSharp>0.){ vec3 m=(texture(uTex,vUV+vec2(px.x,0.)).rgb+texture(uTex,vUV-vec2(px.x,0.)).rgb+texture(uTex,vUV+vec2(0.,px.y)).rgb+texture(uTex,vUV-vec2(0.,px.y)).rgb)*.25; c=max(c+clamp((c-m)*uSharp,-.12,.12),0.); } float ao=contact(vUV)*step(.0,uInk); c*=mix(vec3(1.),vec3(.40,.37,.47),ao); vec3 bl=min(texture(uBloom,vUV).rgb,vec3(1.6)); c+=bl*.95*uAmt;
  if(uRain>0.) c=mix(c,c*.86+vec3(.14,.16,.19),uRain*.5*max(streak(vUV,95.,2.6),streak(vUV+.37,60.,2.1)));
  if(uInk>0.){ // hairlines in a darker shade of whatever they cross: clear round people and cars, barely there on the painted scenery
    float k=line(vUV,px*sc*.85), id=.99; if(k>.01) for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++){ vec4 t=texture(uG,vUV+vec2(x,y)*px*sc*1.2); if(t.a>.5) id=min(id,t.b); }
    float z=.12/max(D(vUV),1e-5), fig=1.-smoothstep(.155,.185,id); c=mix(c,c*mix(vec3(.42,.42,.50),vec3(.16,.13,.17),fig),k*mix(.42*(1.-smoothstep(18.,70.,z)),.92,fig)*uInk); }
  c*=uExposure; c=c*(1.+c*.10)/(1.+c*.30); c=pow(clamp(c*1.27,0.,1.),vec3(1/2.2)); float l=dot(c,vec3(.3,.56,.14)); c=mix(vec3(l),c,1.16);
  c=mix(c,c*c*(3.-2.*c),.30); c+=mix(vec3(-.004,.006,.022),vec3(.016,.006,-.014),smoothstep(.15,.8,l)); vec2 v=(vUV-.5)*vec2(1.,.9); c*=1.-.12*smoothstep(.18,.75,dot(v,v)*2.);          // cool shade, warm light, gentle lens falloff
  o=vec4(c+(h(gl_FragCoord.xy*.37+fract(uTime)*17.)-.5)*.012,1); }
