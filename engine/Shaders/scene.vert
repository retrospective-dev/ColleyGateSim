layout(location=0) in vec3 aP; layout(location=1) in vec3 aN; layout(location=2) in vec2 aUV; layout(location=3) in vec4 aC; layout(location=4) in float aM;
#ifdef INSTANCED
layout(location=5) in mat4 iM; layout(location=9) in vec4 iT;
#endif
#ifdef SKINNED
layout(location=5) in uvec4 aB; layout(location=6) in vec4 aW; layout(location=7) in vec4 iT; layout(location=8) in vec4 iA; layout(location=9) in vec4 iB; layout(location=10) in int iO;
layout(std430,binding=0) readonly buffer Bones{ mat4 bone[]; }; flat out vec4 vA,vB;
#endif
uniform mat4 uVP; uniform float uTime;
out vec3 vP, vN, vL; centroid out vec3 vQ; out vec2 vUV; out vec4 vC; flat out int vM; flat out vec4 vT;
invariant gl_Position;
void main(){
  vec4 p = vec4(aP,1); vec3 n = aN; vT = vec4(1,1,1,0); vL = aP;
#ifdef INSTANCED
  vT = iT; float hurt = floor(iT.a/4.+.01); if (hurt>0.) { p.xyz += hurt*.016*vec3(sin(aP.z*4.3+aP.y*6.1),sin(aP.x*5.2+aP.z*3.7)*.8,sin(aP.y*7.3+aP.x*4.1)); vT.a -= hurt*4.; }  // crumpled bodywork
  p = iM*p; mat3 L = mat3(iM); n = normalize(L*(n/max(vec3(dot(L[0],L[0]),dot(L[1],L[1]),dot(L[2],L[2])),1e-8)));
#endif
#ifdef SKINNED
  vT=iT; vA=iA; vB=iB; mat4 S=bone[iO+int(aB.x)]*aW.x+bone[iO+int(aB.y)]*aW.y+bone[iO+int(aB.z)]*aW.z+bone[iO+int(aB.w)]*aW.w; p=S*p; n=normalize(mat3(S)*n);
#endif
  vM = int(aM+.5);
  if (vM==8||vM==26) p.xz += sin(uTime*1.3+p.x*.35+p.z*.21+vec2(0,1.7))*.045*clamp(aP.y-1.,0.,4.);
  vP = vQ = p.xyz; vN = n; vUV = aUV; vC = aC; gl_Position = uVP*p;
}
