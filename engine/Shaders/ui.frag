in vec2 vUV,vP; in vec4 vC; flat in int vM; flat in vec2 vS; flat in float vR; out vec4 o; uniform sampler2D uFont,uMap,uHand;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
void main(){ o=vC;
 if(vM==1||vM==4){ float s=vM==1?texture(uFont,vUV).r:texture(uHand,vUV).r, w=max(fwidth(s)*.7,.01); o.a*=smoothstep(.5-w,.5+w,s); }
 else if(vM==2){ o.rgb=texture(uMap,vUV).rgb; if(any(lessThan(vUV,vec2(0)))||any(greaterThan(vUV,vec2(1)))) o.rgb=vec3(.92,.87,.76); if(vR>0.) o.a*=1.-smoothstep(vR-1.5,vR,distance(vP,vS)); }
 else if(vM==3){ // a carved plate: rounded bronze rim, lit from above, round a parchment face
   float r=min(18.,vS.y*.30), bd=vS.y>90.?6.5:4.; vec2 z=vS-5., p=vUV*vS, q=abs(p-z*.5)-z*.5+r, e=abs(p-vec2(2.5,4.5)-z*.5)-z*.5+r; float d=length(max(q,0.))+min(max(q.x,q.y),0.)-r, d2=length(max(e,0.))+min(max(e.x,e.y),0.)-r;
   float body=1.-smoothstep(-.6,.6,d), rim=smoothstep(-bd-.6,-bd+.6,d), t=clamp((d+bd)/bd,0.,1.), y=p.y/z.y; vec3 br=mix(vec3(.93,.66,.27),vec3(.42,.22,.10),smoothstep(.1,.95,y+.22*(t-.5))); br*=1.+.35*(1.-smoothstep(0.,.35,abs(t-.45))); br=mix(br,vec3(.16,.08,.06),smoothstep(-1.8,-.8,d));
   vec3 fa=vC.rgb*mix(1.04,.90,y)*(.965+.05*n(p*.045)+.03*n(p*.2)); fa*=1.-.26*(1.-smoothstep(0.,7.,-d-bd)); vec3 k=vec3(.10,.05,.07); float drop=(1.-smoothstep(-1.,4.,d2))*.5; o=vec4(mix(k,mix(fa,br,rim),body),vC.a*max(body,drop)); }
 else if(vM==5){ float d=length(vUV), an=fract(atan(vUV.x,-vUV.y)/6.2831853+1.), px=1./vS.y;
   if(vR>.5) o.a*=1.-smoothstep(1.-1.2*px,1.+1.2*px,d);
   else { float u=an/max(vS.x,.01), wd=.085+.03*sin(an*6.2831853); o.a*=step(u,1.)*(1.-smoothstep(wd*.5-px,wd*.5+px,abs(d-.96))); } }
 else if(vR>0.){ vec2 q=abs(vUV-.5)*vS-vS*.5+vR; float d=length(max(q,0.))-vR; o.a*=1.-smoothstep(-.8,.4,d); } }
