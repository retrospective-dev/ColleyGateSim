layout(location=0) in vec3 aP; layout(location=4) in float aM;
#ifdef INSTANCED
layout(location=5) in mat4 iM;
#endif
#ifdef SKINNED
layout(location=5) in uvec4 aB; layout(location=6) in vec4 aW; layout(location=10) in int iO; layout(std430,binding=0) readonly buffer Bones{ mat4 bone[]; };
#endif
uniform mat4 uVP;
#ifdef NEAR
uniform float uTime;
#endif
invariant gl_Position;
void main(){ vec4 p=vec4(aP,1);
#ifdef INSTANCED
 p=iM*p;
#endif
#ifdef SKINNED
 p=(bone[iO+int(aB.x)]*aW.x+bone[iO+int(aB.y)]*aW.y+bone[iO+int(aB.z)]*aW.z+bone[iO+int(aB.w)]*aW.w)*p;
#endif
#ifdef NEAR
 int vM=int(aM+.5); if(vM==8||vM==26) p.xz+=sin(uTime*1.3+p.x*.35+p.z*.21+vec2(0,1.7))*.045*clamp(aP.y-1.,0.,4.);   // as in scene.vert
#endif
 gl_Position=uVP*p; }
