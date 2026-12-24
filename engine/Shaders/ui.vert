layout(location=0) in vec2 aP; layout(location=1) in vec2 aUV; layout(location=2) in vec4 aC; layout(location=3) in float aM; layout(location=4) in vec2 aS; layout(location=5) in float aR;
uniform vec2 uScreen; out vec2 vUV,vP; out vec4 vC; flat out int vM; flat out vec2 vS; flat out float vR;
void main(){ vUV=aUV; vP=aP; vC=aC; vM=int(aM+.5); vS=aS; vR=aR; gl_Position=vec4(aP/uScreen*vec2(2,-2)+vec2(-1,1),0,1); }
