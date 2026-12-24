in vec2 vUV,vP; in vec4 vC; flat in int vM; flat in vec2 vS; flat in float vR; out vec4 o; uniform sampler2D uFont,uMap,uHand;
float h(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
void main(){ o=vC;
 if(vM==1||vM==4){ float s=vM==1?texture(uFont,vUV).r:texture(uHand,vUV).r, w=max(fwidth(s)*.7,.01); o.a*=smoothstep(.5-w,.5+w,s); if(vM==4) o.a*=mix(.80,1.,smoothstep(.25,.45,n(vP*vec2(.22,.7)))); }
 else if(vM==2){ vec2 wob=(vec2(n(vP*.09),n(vP*.09+30.))-.5)*.0016; o.rgb=texture(uMap,vUV+wob).rgb; if(any(lessThan(vUV,vec2(0)))||any(greaterThan(vUV,vec2(1)))) o.rgb=vec3(.92,.87,.76); o.rgb*=.95+.08*n(vP*.5); if(vR>0.) o.a*=1.-smoothstep(vR-1.5,vR,distance(vP,vS)); }
 else if(vM==3){ vec2 p=vUV*vS; float br=n(vec2(p.x*.012+vP.y*.01,p.y*.55))*.6+n(vec2(p.x*.03,p.y*1.3))*.4, l=4.+16.*br, r=4.+30.*br*br, t=2.+4.*n(vec2(p.x*.03,vP.y*.01+3.)), b=2.+5.*n(vec2(p.x*.025,9.));
   o.a*=smoothstep(l-1.,l+1.,p.x)*smoothstep(r-1.,r+1.5,vS.x-p.x)*smoothstep(t-.8,t+.8,p.y)*smoothstep(b-.8,b+.8,vS.y-p.y)*mix(1.,.90,smoothstep(.6,.75,br)); }
 else if(vM==5){ float d=length(vUV), an=fract(atan(vUV.x,-vUV.y)/6.2831853+.02), px=1./vS.y, edge=.012*(n(vUV*7.)-.5);
   if(vR>.5) o.a*=1.-smoothstep(1.-1.2*px,1.+1.2*px,d+edge*2.);
   else { float u=an/max(vS.x,.01), wd=mix(.10,.028,smoothstep(0.,1.,u))*(.8+.4*n(vec2(an*22.,1.))), c0=.97-.02*sin(an*6.28), split=n(vec2(an*5.,d*vS.y*.75)); o.a*=step(u,1.)*(1.-smoothstep(wd*.5-px,wd*.5+px,abs(d+edge-c0)))*mix(1.,smoothstep(.34,.46,split),smoothstep(.45,1.,u)); } }
 else if(vR>0.){ vec2 q=abs(vUV-.5)*vS-vS*.5+vR; float d=length(max(q,0.))-vR; o.a*=1.-smoothstep(-.8,.4,d); } }
