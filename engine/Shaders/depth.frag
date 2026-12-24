#if defined(NEAR)
void main(){ if(gl_FragCoord.z>.18) discard; }          // things the scene shader drops right by the camera
#elif defined(INSTANCED)
// leaf cards cast leaves, not squares; the same cells as scene.frag
in vec2 vUV; flat in float vS; float h1(vec2 p){ uvec2 q=uvec2(ivec2(floor(p*16.)))*uvec2(1597334677u,3812015801u); uint n=(q.x^q.y)*1597334677u; n^=n>>15; n*=2246822519u; n^=n>>13; return float(n)*(1./4294967295.); }
void main(){ if(vS<0.) return; vec2 gg=vUV*1.75+vS*7., gi=floor(gg), gf=fract(gg)-.5; float an=6.28*h1(gi+3.); gf=mat2(cos(an),sin(an),-sin(an),cos(an))*gf; if(length(vUV)>.98||length(gf*vec2(1.,2.1))>.46) discard; }
#else
void main(){}
#endif
