in vec2 vUV,vP; in vec4 vC; flat in int vM; flat in vec2 vS; flat in float vR; out vec4 o; uniform sampler2D uFont,uMap;
void main(){ o=vC;
 if(vM==1){ float s=texture(uFont,vUV).r, w=max(fwidth(s)*.7,.01); o.a*=smoothstep(.5-w,.5+w,s); }
 else if(vM==2){ o.rgb=texture(uMap,vUV).rgb; if(any(lessThan(vUV,vec2(0)))||any(greaterThan(vUV,vec2(1)))) o.rgb=vec3(.12,.14,.13); if(vR>0.) o.a*=1.-smoothstep(vR-1.5,vR,distance(vP,vS)); }
 else if(vR>0.){ vec2 q=abs(vUV-.5)*vS-vS*.5+vR; float d=length(max(q,0.))-vR; o.a*=1.-smoothstep(-.8,.4,d); } }
