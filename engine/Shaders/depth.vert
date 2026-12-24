layout(location=0) in vec3 aP; layout(location=4) in float aM;
#ifdef INSTANCED
layout(location=5) in mat4 iM; layout(location=2) in vec2 aUV; layout(location=3) in vec4 aC; out vec2 vUV; flat out float vS;
#endif
#ifdef SKINNED
layout(location=10) in uvec4 aB; layout(location=11) in int aI;
struct Figure { mat4 bone[18]; vec4 col[6]; vec4 face, gaze; }; layout(std430,binding=3) readonly buffer Figures { Figure fig[]; };
#endif
uniform mat4 uVP;
invariant gl_Position;
void main(){ vec4 p=vec4(aP,1);
#ifdef INSTANCED
 p=iM*p; vUV=aUV; vS=abs(aM-26.)<.5?aC.a:-1.;
#endif
#ifdef SKINNED
 float wb=float(aB.z)/255.; p=(fig[aI].bone[aB.x]*(1.-wb)+fig[aI].bone[aB.y]*wb)*p;
#endif
 gl_Position=uVP*p; }
