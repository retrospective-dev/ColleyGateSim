in vec2 vUV; out vec4 o; uniform sampler2D uTex,uBloom; uniform float uAmt,uExposure,uTime,uRain,uAspect;
float h(vec2 p){ return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453); }
float streak(vec2 uv,float s,float sp){ uv.x*=uAspect; uv.x+=uv.y*.06; uv*=vec2(s,s*.055); uv.y+=uTime*sp+h(vec2(floor(uv.x),3.))*9.; vec2 i=floor(uv),f=fract(uv); return step(.86,h(i))*smoothstep(.5,.0,abs(f.x-.5)*3.)*smoothstep(0.,.3,f.y)*smoothstep(1.,.5,f.y); }
void main(){
  vec3 c=texture(uTex,vUV).rgb+texture(uBloom,vUV).rgb*.55*uAmt; 
  if(uRain>0.) c=mix(c,c+.12*dot(c,vec3(.33))+.05,uRain*.5*(streak(vUV,90.,2.6)+streak(vUV+.37,55.,2.1)));
  c*=uExposure; c=(c*(2.51*c+.03))/(c*(2.43*c+.59)+.14); c=pow(clamp(c,0.,1.),vec3(1/2.2));
  vec2 q=vUV-.5; c*=1.-dot(q,q)*.38; c+=(h(gl_FragCoord.xy+fract(uTime))-.5)/255.; o=vec4(c,1); }
