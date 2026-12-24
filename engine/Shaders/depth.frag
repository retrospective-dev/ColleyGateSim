#ifdef NEAR
void main(){ if(gl_FragCoord.z>.18) discard; }          // things the scene shader drops right by the camera
#else
void main(){}
#endif
