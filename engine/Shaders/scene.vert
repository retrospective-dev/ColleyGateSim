layout(location=0) in vec3 aP; layout(location=1) in vec3 aN; layout(location=2) in vec2 aUV; layout(location=3) in vec4 aC; layout(location=4) in float aM;
#ifdef INSTANCED
layout(location=5) in mat4 iM; layout(location=9) in vec4 iT;
#endif
#ifdef SKINNED
layout(location=10) in uvec4 aB; layout(location=11) in int aI; flat out vec4 vF, vG, vBrow;
struct Figure { mat4 bone[18]; vec4 col[6]; vec4 face, gaze; }; layout(std430,binding=3) readonly buffer Figures { Figure fig[]; };
#endif
uniform mat4 uVP; uniform float uTime;
out vec3 vP, vN, vL; centroid out vec3 vQ; out vec2 vUV; out vec4 vC; flat out int vM; flat out vec4 vT;
invariant gl_Position;
void main(){
  vec4 p = vec4(aP,1); vec3 n = aN; vT = vec4(1,1,1,0); vL = aP;
#ifdef INSTANCED
  p = iM*p; mat3 L = mat3(iM); n = normalize(L*(n/max(vec3(dot(L[0],L[0]),dot(L[1],L[1]),dot(L[2],L[2])),1e-8))); vT = iT;
#endif
#ifdef SKINNED
  float wb=float(aB.z)/255.; mat4 B=fig[aI].bone[aB.x]*(1.-wb)+fig[aI].bone[aB.y]*wb; p=B*p; n=normalize(mat3(B)*n); vT=vec4(fig[aI].col[aB.w].rgb,float(aB.w)); vF=fig[aI].face; vG=fig[aI].gaze; vBrow=fig[aI].col[3];
#endif
  vM = int(aM+.5);
  if (vM==8||vM==26) p.xz += sin(uTime*1.3+p.x*.35+p.z*.21+vec2(0,1.7))*.045*clamp(aP.y-1.,0.,4.);
  if (vM==36) p.xz += (sin(uTime*2.1+p.x*.9+p.z*.7+vec2(0,1.3))*.6+sin(uTime*5.3+p.x*3.1)*.25)*.05*aUV.y*aUV.y;
  vP = vQ = p.xyz; vN = n; vUV = aUV; vC = aC; gl_Position = uVP*p;
}
