layout(location=0) in vec3 aP; layout(location=4) in float aM;
#ifdef INSTANCED
layout(location=5) in mat4 iM;
#endif
uniform mat4 uVP;
void main(){ vec4 p=vec4(aP,1);
#ifdef INSTANCED
 p=iM*p;
#endif
 gl_Position=uVP*p; }
