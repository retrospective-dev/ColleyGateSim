in vec2 vUV; out vec4 o; uniform sampler2D uTex; uniform vec2 uStep; uniform int uFirst;
void main(){
  if(uFirst==1){ vec3 c=vec3(0); for(int x=-1;x<2;x+=2)for(int y=-1;y<2;y+=2) c+=min(texture(uTex,vUV+uStep*vec2(x,y)).rgb,vec3(2.2)); c*=.25; if(any(isnan(c))) c=vec3(0); float l=max(c.r,max(c.g,c.b)); o=vec4(c*max(l-1.1,0.)/max(l,1e-3),1); return; }
  float w[5]=float[](.227,.194,.121,.054,.016); vec3 c=texture(uTex,vUV).rgb*w[0]; for(int i=1;i<5;i++) c+=(texture(uTex,vUV+uStep*i).rgb+texture(uTex,vUV-uStep*i).rgb)*w[i]; o=vec4(c,1); }
