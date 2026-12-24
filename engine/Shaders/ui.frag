in vec2 vUV,vP; in vec4 vC; flat in int vM; flat in vec2 vS; flat in float vR; out vec4 o; uniform sampler2D uFont,uMap,uHand;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
void main(){ o=vC;
 if(vM==1||vM==4){ float s=vM==1?texture(uFont,vUV).r:texture(uHand,vUV).r, w=max(fwidth(s)*.7,.01); o.a*=smoothstep(.5-w,.5+w,s); }
 else if(vM==2){ o.rgb=texture(uMap,vUV).rgb; if(any(lessThan(vUV,vec2(0)))||any(greaterThan(vUV,vec2(1)))) o.rgb=vec3(.92,.87,.76); if(vR>0.) o.a*=1.-smoothstep(vR-1.5,vR,distance(vP,vS)); }
 else if(vM==3){ // soft rounded card
   vec2 p=(vUV-.5)*vS; float r=min(10.,vS.y*.25); vec2 q=abs(p)-vS*.5+r+4.; float d=length(max(q,0.))+min(max(q.x,q.y),0.)-r; float body=1.-smoothstep(-.6,.6,d), sh=.22*(1.-smoothstep(-2.,5.,d)); o=vec4(mix(vec3(.02,.03,.06),vC.rgb,body),vC.a*max(body,sh)); }
 else if(vM==5){ float d=length(vUV), an=fract(atan(vUV.x,-vUV.y)/6.2831853+1.), px=1./vS.y;
   if(vR>.5) o.a*=1.-smoothstep(1.-1.2*px,1.+1.2*px,d);
   else { float u=an/max(vS.x,.01), wd=.05; o.a*=step(u,1.)*(1.-smoothstep(wd*.5-px,wd*.5+px,abs(d-.96))); } }
 else if(vR>0.){ vec2 q=abs(vUV-.5)*vS-vS*.5+vR; float d=length(max(q,0.))-vR; o.a*=1.-smoothstep(-.8,.4,d); } }
