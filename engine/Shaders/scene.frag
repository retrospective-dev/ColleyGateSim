in vec3 vP, vN, vL; centroid in vec3 vQ; in vec2 vUV; in vec4 vC; flat in int vM; flat in vec4 vT; layout(location=0) out vec4 o; layout(location=1) out vec4 g;
uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uTime,uNight,uFog,uWet,uCloud; uniform mat4 uSM[3]; uniform sampler2DArrayShadow uShadow; uniform sampler2D uFont,uAlb; uniform int uTexOn;
uniform int uNL; uniform vec4 uLP[28],uLC[28],uLD[28];
// Anime film look: scenery is a detailed background painting in soft real light, people and cars are cel painted over it. Fine lines are added in post.frag from the depth, normal and id written here.
// Ways into buildings: boxes cut out for open doors, and the outline of the one building that can be seen into.
uniform int uCutN,uPolyN; uniform vec4 uCutC[8],uCutD[8],uPoly[64],uPolyY; uniform float uIndoor;
uniform int uWinN; uniform vec4 uWinC[24],uWinD[24];          // windows the sun is coming through: centre xz, half width, sill; direction xz, head
bool gone(vec3 p,bool ground){
  if(!ground) for(int i=0;i<uCutN;i++){ vec2 q=p.xz-uCutC[i].xy, d=uCutD[i].xy; if(abs(dot(q,d))<uCutC[i].z&&dot(q,vec2(-d.y,d.x))<.38&&dot(q,vec2(-d.y,d.x))>-.45&&p.y>uCutD[i].z&&p.y<uCutD[i].w) return true; }
  if(uPolyN<3||p.y<uPolyY.x||p.y>uPolyY.y) return false;
  float d=1e9; bool in_=false; for(int i=0,j=uPolyN-1;i<uPolyN;j=i++){ vec2 a=uPoly[i].xy,b=uPoly[j].xy,e=b-a,w=p.xz-a,q=w-e*clamp(dot(w,e)/max(dot(e,e),1e-6),0.,1.); d=min(d,dot(q,q)); if((a.y>p.z)!=(b.y>p.z)&&p.x<(b.x-a.x)*(p.z-a.y)/(b.y-a.y)+a.x) in_=!in_; }
  if(in_&&d>.0004) return true; if(uPolyY.z<.5||ground) return false; float r=(vM==6||vM==7)?.75:.14; return d<r*r; }
float h1(vec2 p){ uvec2 q=uvec2(ivec2(floor(p*16.)))*uvec2(1597334677u,3812015801u); uint n=(q.x^q.y)*1597334677u; n^=n>>15; n*=2246822519u; n^=n>>13; return float(n)*(1./4294967295.); }
uniform sampler2D uNoise; float ns(vec2 p){ vec2 i=floor(p),f=p-i; f=f*f*(3.-2.*f); return textureLod(uNoise,(i+f+.5)/256.,0.).r; }
float box(vec2 a, vec2 b, vec2 p){ vec2 q=smoothstep(a-.012,a+.012,p)*(1.-smoothstep(b-.012,b+.012,p)); return q.x*q.y; }
float cut(float t,float x,float w){ return smoothstep(t-w,t+w,x); }
vec3 sat(vec3 c,float s){ return max(mix(vec3(dot(c,vec3(.3,.55,.15))),c,s),0.); }
float shadow(vec3 p, vec3 n){
  float d=distance(p,uEye); 
  for(int i=0;i<3;i++){
    float tx=i==0?.022:i==1?.08:.3; vec3 q=(uSM[i]*vec4(p+n*tx*2.2,1)).xyz; q.xy=q.xy*.5+.5; vec2 e=abs(q.xy-.5);
    if(max(e.x,e.y)<.49){ float s=0.; vec2 t=vec2(1./2048.); float b=.00006*(i+1);
      for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++) s+=texture(uShadow,vec4(q.xy+vec2(x,y)*t*1.1,i,q.z-b)); s/=9.;
      return i==2?mix(s,1.,smoothstep(.36,.49,max(e.x,e.y))):s; } }
  return 1.; }
float fbm(vec2 p){ return ns(p)*.5+ns(p*2.03+17.)*.27+ns(p*4.1+5.)*.15+ns(p*8.3+31.)*.08; }
// short dashes of paint scattered over the ground
float dabs(vec2 w,float cell,float dens,vec2 sz){ vec2 id=floor(w/cell); float r=h1(id+31.); vec2 f=fract(w/cell)-.5-(vec2(h1(id+3.),h1(id+9.))-.5)*.4; f.x+=f.y*(r-.5)*1.6; return step(r,dens)*(1.-smoothstep(.7,1.,length(f/sz))); }
#ifdef SKINNED
flat in vec4 vF,vG,vBrow;          // face: blink, mouth open, smile, brow; gaze: x, y, eye colour, how sleepy the lids are
float band(float d,float w,float aa){ return 1.-smoothstep(w-aa,w+aa,abs(d)); }
float inside(float d,float aa){ return 1.-smoothstep(-aa,aa,d); }
void face(inout vec3 a,inout vec3 em){
  vec2 u=vUV; float aa=max(length(fwidth(u))*.55,.00010), sx=u.x<0.?-1.:1.; vec3 skin=a, line=skin*vec3(.30,.17,.16), dark=mix(vec3(.022,.014,.016),vBrow.rgb*.22,.35);
  a=mix(a,a*vec3(1.10,.72,.68),.30*exp(-pow(length((vec2(abs(u.x)-.043,u.y-.068))/vec2(.019,.011)),2.)));          // colour in the cheeks
  a=mix(a,a*vec3(.80,.66,.70),.80*smoothstep(.146,.160,u.y+.004*sin(u.x*210.+1.)));                                     // the fringe's shadow
  vec2 p=vec2(abs(u.x)-.0320,u.y-.0975); float bl=vF.x, x=p.x;
  float yL=-.0100*(1.-pow(abs(x-.001)/.0168,2.2))+.0012*x/.016, open=.0128*(1.-pow(abs(x+.0012)/.0178,2.6))+.09*x; float yU=mix(open*(1.-.30*vG.w),yL+.0008,bl); float wide=step(abs(x),.0172);
  float w=inside(p.y-yU,aa)*inside(yL-p.y,aa)*inside(abs(x)-.0160,aa); vec3 sc=vec3(.86,.86,.88)*mix(1.,.60,smoothstep(.0075,.0,yU-p.y)); a=mix(a,sc,w);
  vec2 q=vec2(x-vG.x*sx*.0042+.0006,p.y-vG.y*.0032-.0006); float e=length(q/vec2(.0094,.0122)); float irm=inside((e-1.)*.0094,aa); vec3 ic=mix(vec3(.115,.055,.030),vG.z>.66?vec3(.055,.135,.215):vG.z>.4?vec3(.075,.135,.070):vec3(.135,.065,.032),step(.4,vG.z)); 
  vec3 ir=mix(ic*3.3,ic*.42,smoothstep(-.0095,.0065,q.y)); ir=mix(ir,ic*5.2,.65*exp(-pow(length((q-vec2(0.,-.0066))/vec2(.0055,.0034)),2.))); ir*=.86+.28*ns(vec2(atan(q.y,q.x)*9.,e*2.)); ir=mix(ir,ic*.16,smoothstep(.80,.97,e)); ir=mix(ir,vec3(.010,.008,.010),inside((length(q/vec2(.0042,.0060))-1.)*.0042,aa)); ir*=mix(1.,.45,smoothstep(.0060,.0008,yU-p.y)); a=mix(a,ir,irm*w);
  vec2 hq=vec2((x*sx-vG.x*.0042)+.0036,p.y-vG.y*.0032-.0052); float hi=inside((length(hq/vec2(.0027,.0033))-1.)*.0027,aa)+.8*inside((length((hq-vec2(.0064,-.0100))/vec2(.0014,.0015))-1.)*.0014,aa); hi*=w; a=mix(a,vec3(1.),clamp(hi,0.,1.)); em+=vec3(.55)*hi*(1.-uNight*.7);
  float th=mix(.0011,.0032,smoothstep(-.016,.012,x))*(1.-smoothstep(.0135,.0205,x))*(1.-smoothstep(.0135,.0185,-x)); float up=p.y-yU-th*.55; a=mix(a,dark,inside(abs(up)-th,aa)*step(-.019,x)*step(x,.0205));                 // upper lashes, heavier outwards
  float wing=p.y-yU-.0026-(x-.0125)*.55; a=mix(a,dark,inside(abs(wing)-.0011*(1.-smoothstep(.014,.0225,x)),aa)*smoothstep(.0105,.0130,x)*step(x,.0225));
  a=mix(a,dark*1.6+skin*.12,.85*inside(abs(p.y-yL+.0006)-.00058*smoothstep(-.012,.010,x),aa)*step(abs(x-.002),.0145));                                                                                                            // lower lid
  a=mix(a,line,.55*band(p.y-open-.0068-.10*max(x,0.),.00042,aa)*smoothstep(-.0145,-.008,x)*(1.-smoothstep(.011,.017,x)));                                                                                                          // crease
  float bx=x/.0185, by=.0262+vF.w*.0052-.0050*bx*bx-(vF.w<0.?-vF.w*.0040*(1.-smoothstep(-1.,.4,bx)):0.); a=mix(a,vBrow.rgb*.36+vec3(.012,.008,.008),.94*inside(abs(p.y-by)-.00185*(1.-smoothstep(-.1,1.12,bx))*smoothstep(-1.10,-.80,bx)-.0003,aa)*step(abs(bx),1.1));
  a=mix(a,skin*vec3(.72,.52,.50),.75*inside(length((vec2(u.x-.0022,u.y-.0592))/vec2(.0058,.0021))*.0021-.0021,aa)); a=mix(a,min(skin*1.22,vec3(1.)),.38*inside(length((vec2(u.x+.0012,u.y-.0690))/vec2(.0016,.0026))*.0016-.0016,aa*2.));   // nose: a touch of shade, a touch of light
  float mw=mix(.0135,.0175,vF.z), mx=u.x/mw, my=u.y-.0385-vF.z*.0042*mx*mx+.0010*(1.-mx*mx), o=vF.y*.0090*(1.-mx*mx); float mo=inside(my-.0006-o*.25,aa)*inside(-my-o,aa)*step(abs(mx),1.)*smoothstep(.02,.10,vF.y); a=mix(a,vec3(.16,.028,.030),mo); a=mix(a,vec3(.80,.78,.76),mo*inside(-(my-o*.25+.0026),aa)*step(.35,vF.y)); a=mix(a,vec3(.44,.12,.12),mo*inside(length((vec2(u.x,my+o*1.05))/vec2(.0085,.0036))*.0036-.0036,aa));
  a=mix(a,line,.92*band(my-(vF.y>.02?.0006+o*.25:0.),.00062*(1.-.55*mx*mx),aa)*step(abs(mx),1.)); a=mix(a,skin*vec3(.80,.55,.53),.42*inside(length((vec2(u.x,u.y-.0315+o))/vec2(.0075,.0012))*.0012-.0012,aa)); }
void figure(inout vec3 a,inout vec3 N,vec3 V,inout float id,inout float ink,inout vec3 em,inout float gloss,inout bool skinny,inout float sheen){
  int pal=int(vT.a+.5); a=vT.rgb*vC.rgb; id=.045+.018*float(pal); float dist=distance(vP,uEye);
  if(vM==32||vM==33){ skinny=true; a*=mix(vec3(1.0,.96,.96),vec3(1.03,.93,.90),smoothstep(.1,.5,a.r)); if(vM==33&&vC.a>.5&&dist<30.) face(a,em); if(vM==33) ink=.8; }
  else if(vM==35){ ink=.75; id=.099; float s=ns(vec2(vUV.x*620.,vUV.y*2.2))*.6+ns(vec2(vUV.x*1500.,vUV.y*3.))*.4, k=1.-smoothstep(4.,14.,dist); a*=mix(1.,mix(.62,1.32,s),k); a*=mix(.70,1.06,smoothstep(.0,.35,vUV.y))*mix(1.,.88,smoothstep(.75,1.,vUV.y));          // strands, darker at the parting
    float ng=N.y+.10*(s-.5)+.035*sin(vUV.x*160.), sh=smoothstep(.40,.47,ng)*(1.-smoothstep(.57,.66,ng)); a=mix(a,a*2.1+vec3(.055,.050,.055),sh*.80*step(.6,vC.a)); }
  else { // cloth: creases gather where it bends, drawn with the same clean edge as the rest of the shading
    float f=vC.a*(1.-smoothstep(9.,26.,dist)); if(f>.02){ vec2 u=vUV, q=vec2(u.x*3.6+sin(u.y*11.)*.35,u.y*19.+u.x*(pal==2?6.:-7.)+ns(u*7.)*1.5), e=vec2(.0,.10); float c0=ns(q), c1=ns(q+e), c2=ns(q+vec2(.05,0.)); float ridge=smoothstep(.42,.80,c0), r1=smoothstep(.42,.80,c1), r2=smoothstep(.42,.80,c2); vec3 T=normalize(cross(vec3(0.,1.,0.),N)+vec3(1e-4)); N=normalize(N+(vec3(0.,1.,0.)*(ridge-r1)*2.0+T*(ridge-r2)*.8)*f*1.5); float under=smoothstep(.10,.0,abs(c0-.44))*smoothstep(.0,.05,c1-c0)*smoothstep(.35,.8,f)*smoothstep(.35,.7,ns(u*9.+3.)); a*=1.-.34*under; }
    float weave=pal==2?.16:.07; a*=1.+weave*(ns(vec2(vUV.x*900.+vUV.y*900.,vUV.y*420.))-.5)*(1.-smoothstep(2.,6.,dist)); if(pal==2){ a*=1.-.35*(1.-smoothstep(.0012,.0030,abs(vL.z-.004)))*step(.10,abs(vL.x))*(1.-smoothstep(6.,12.,dist)); }
    if(pal==1&&vL.z<0.&&abs(vL.x)<.17&&vL.y>.905&&vL.y<1.31){ float k=1.-smoothstep(8.,16.,dist), z=abs(vL.x); float pk=abs(vL.y-1.005+(z-.09)*.9); a*=1.-.45*k*(1.-smoothstep(.0012,.0032,pk))*step(.065,z)*step(z,.125); }
    sheen=.10*pow(1.-max(dot(N,V),0.),3.); } }
#endif
void main(){
  vec3 N=normalize(vN), V=normalize(uEye-vP), a=pow(vC.rgb,vec3(2.2)), em=vec3(0); float dist=distance(vP,uEye), gloss=0., al=1., ink=1., id=.1, soft=0., rim=1.; vec2 w=vP.xz; bool skinny=false; float sheen=0.;
  if(uCutN+uPolyN>0&&gone(vQ,vM==3||vM==4||vM==5||vM==10||vM==14||vM==16||vM==17||vM==18||vM==23||vM==27)) discard;
  if(uPolyN>0&&uPolyY.z>.5&&dist<40.&&abs(dot(N,V))<.045&&abs(N.y)>.7) discard; // ground seen edge-on through the room
  if(uTexOn==1){ vec4 t=texture(uAlb,vUV); if(t.a<.4) discard; a*=t.rgb; }
#ifndef SKINNED
  if(dot(N,V)<0.&&vM!=26) N=-N;
#endif
  float fw=max(length(fwidth(w)),1e-4), fu=max(length(fwidth(vUV)),1e-4);
  
#ifdef SKINNED
  figure(a,N,V,id,ink,em,gloss,skinny,sheen);
#else
  if(vM==1){ a=sat(a,.92)*1.12; vec2 b=vUV/vec2(.225,.075); float r=floor(b.y); b.x+=mod(r,2.)*.5; vec2 f=fract(b), q=floor(b); float k=1.-smoothstep(.12,.55,fu/.075), m=min(min(f.x,1.-f.x)*3.,min(f.y,1.-f.y)), mo=1.-smoothstep(.06,.06+max(.08,fu/.075),m), v=h1(q+5.);
    vec3 br=a*mix(.74,1.16,v)*mix(vec3(1.),vec3(.82,.80,.92),step(.86,h1(q+11.))); br*=mix(.92,1.05,ns(vUV*42.)); a=mix(a*.96,mix(br,vec3(.50,.45,.39)*.62,mo*.75),k); a*=mix(.76,1.10,smoothstep(.25,.75,fbm(vUV*.55))); a=mix(a,a*vec3(.62,.66,.62),.55*smoothstep(.55,.8,fbm(vUV*vec2(1.3,.22)+3.))); id=.2; }
  else if(vM==2){ a=sat(a,1.05)*1.15; vec2 b=vUV/vec2(.26,.30); float r=floor(b.y); b.x+=mod(r,2.)*.5; vec2 f=fract(b), q=floor(b); float k=1.-smoothstep(.15,.6,fu/.28), e=f.y-.10*pow(abs(f.x-.5)*2.,3.); vec3 t=a*mix(.78,1.14,h1(q))*mix(.80,1.06,smoothstep(.0,.55,e)); t*=1.-.45*(1.-smoothstep(.0,.05+fu,min(f.x,1.-f.x))); a=mix(a*.94,t,k); a*=mix(.80,1.10,fbm(vUV*.6)); a=mix(a,vec3(.16,.19,.09),.42*smoothstep(.56,.80,fbm(vUV*1.5+20.))); id=.3; }
  else if(vM==3||vM==16){ float k=1.-smoothstep(.01,.05,fw), big=fbm(w*.16), mid=fbm(w*1.3+4.); vec3 rd=mix(vec3(.125,.128,.140),vec3(.215,.212,.212),smoothstep(.25,.75,big*.6+mid*.4)); rd*=1.+k*(.55*(h1(w*38.)-.5)+.35*(ns(w*21.)-.5)); float cr=abs(fbm(w*.42+50.)-.5); rd*=1.-.42*(1.-smoothstep(.002,.007+fw*.12,cr))*smoothstep(.70,.80,ns(w*.11+9.)); id=.4;
    if(vM==16){ float kk=ns(w*9.)*.55+ns(w*31.)*.45; a=mix(rd,a*.82,smoothstep(.20,.42,kk)); ink=0.; } else a=rd; gloss=uWet*(.35+.65*smoothstep(.42,.60,fbm(w*.25+2.))); a*=1.-.45*uWet; }
  else if(vM==4){ vec2 b=w/.6; b.x+=mod(floor(b.y),2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.05,.25,fw), j=1.-smoothstep(.008,.022+fw,min(min(f.x,1.-f.x),min(f.y,1.-f.y))); a=vec3(.43,.405,.365)*mix(.84,1.08,h1(floor(b))*k+.5*(1.-k)); a*=mix(.80,1.10,fbm(w*.8))*(1.+.16*(ns(w*26.)-.5)*k); a*=1.-.55*j*k; if(vC.a<.5) a=vec3(.47,.455,.425)*mix(.86,1.08,fbm(w*1.4)); a*=1.-uWet*.38; gloss=uWet*.45; id=.5; }
  else if(vM==5||vM==23||vM==18||vM==36){ float m=fbm(w*.09), m2=fbm(w*.9+7.); vec3 c0=vec3(.075,.165,.030), c1=vec3(.215,.330,.070); if(vM==23){ c0=vec3(.150,.215,.045); c1=vec3(.370,.390,.120); } if(vM==18){ c0=vec3(.035,.085,.025); c1=vec3(.110,.150,.045); }
    a=mix(c0,c1,smoothstep(.22,.78,m*.55+m2*.45)); a=mix(a,c1*vec3(1.35,1.12,.75),.45*smoothstep(.58,.78,fbm(w*.23+40.))); float k=1.-smoothstep(.012,.06,fw), bl=ns(w*23.)*.45+ns(w*57.+9.)*.35+ns(w*6.)*.2; a*=1.+k*1.0*(bl-.5); id=.6; rim=0.; if(vM==36){ a*=mix(.62,1.42,vUV.y)*vC.rgb; N=normalize(vec3(N.x*.25,1.,N.z*.25)); ink=0.; em+=a*uSunCol*.05*vUV.y; } }
  else if(vM==6||vM==7){ // glass: a dim room behind the sky's reflection, slim frame
    vec3 px=dFdx(vP),py=dFdy(vP); vec2 ux=dFdx(vUV),uy=dFdy(vUV); float dt=ux.x*uy.y-uy.x*ux.y; vec3 T=normalize(cross(vec3(0,1,0),N)); vec2 S=vec2(1); if(vM==6){ dt=abs(dt)<1e-12?1e-12:dt; S=clamp(vec2(length((px*uy.y-py*ux.y)/dt),length((py*ux.x-px*uy.x)/dt)),.2,6.); S=round(S*20.)/20.; }
    float sd=vC.a, aa=max(fwidth(vUV.x*S.x),.004); a=sat(a,1.35);
    if(vM==6){ vec2 m=vUV*S, e=min(m,S-m); float t=.052, fr=1.-smoothstep(t-aa,t+aa,min(e.x,e.y)), n=S.x>1.22?3.:S.x>.72?2.:1., c=abs(fract(vUV.x*n+.5)-.5)/n*S.x; if(n>1.) fr=max(fr,1.-smoothstep(.026-aa,.026+aa,c)); fr=max(fr,step(.5,fract(sd*7.3))*(1.-smoothstep(.020-aa,.020+aa,abs(m.y-S.y*.70)))); float ln=(1.-smoothstep(t,t+aa*2.+.012,min(e.x,e.y)))*(1.-fr);
      float cu=max(step(vUV.x,.17+.06*sin(vUV.y*3.+sd*9.)),step(.83-.06*sin(vUV.y*3.+sd*5.),vUV.x)); vec3 cc=mix(vec3(.80,.72,.55),mix(vec3(.62,.13,.10),vec3(.14,.30,.52),step(.5,fract(sd*41.))),step(.5,fract(sd*13.)));
      float di=m.x+m.y*.8+sd*2., fz=.10+.90*pow(1.-max(dot(N,V),0.),4.); vec3 R=reflect(-V,N); vec3 gl=mix(vec3(.030,.036,.045),cc*.34*mix(.7,1.,ns(vec2(vUV.x*26.,1.))),cu); float cl=smoothstep(.45,.72,fbm(R.xy*2.6+R.z*1.7+sd)); vec3 sk=mix(mix(uHorizon,uZenith,clamp(R.y*1.6+.25,0.,1.)),vec3(.92,.94,.96)*max(uSunCol.r*.30,.05),cl*.55)*(1.-uNight*.6); if(R.y<.02) sk*=.45; gl=mix(gl,sk,clamp(fz+.22,0.,.92));
      float on=step(.45,fract(sd*31.7))*uNight; em=mix(vec3(1.,.62,.22),cc*vec3(1.,.55,.2),cu*.6)*on*(1.-fr)*.95; a=mix(mix(gl,vec3(.03),ln*.7),a,fr); }
    else { vec3 v=vec3(dot(V,T),V.y,max(dot(V,N),.06)); float bay=abs(fract(vUV.x/1.5+.5)-.5)*1.5; float fr=max(1.-smoothstep(.035-aa,.035+aa,bay),max(1.-smoothstep(.05,.06,vUV.y),smoothstep(1.84,1.85,vUV.y))); fr=max(fr,1.-smoothstep(.02-aa,.02+aa,abs(vUV.y-1.42)));
      vec3 R=reflect(-V,N); float fz=.10+.90*pow(1.-max(dot(N,V),0.),4.), blind=.5+.5*smoothstep(.2,1.6,vUV.y); vec3 rm=vec3(.026,.030,.036)*mix(1.,1.5,smoothstep(1.9,.2,vUV.y)); float cl=smoothstep(.45,.72,ns(R.xy*3.+R.z*1.7+sd)); vec3 sk=mix(mix(uHorizon,uZenith,clamp(R.y*1.6+.2,0.,1.)),vec3(.92,.94,.96)*max(uSunCol.r*.30,.05),cl*.5); if(R.y<.02) sk=mix(vec3(.10,.10,.11),vec3(.17,.16,.15),ns(vec2(vP.x+vP.z,1.)*.6+R.xz*3.))*(uSunCol*.25+uAmbient); rm=mix(rm,sk,clamp(fz+.14,0.,.92)); em=vec3(1.,.70,.40)*.42*blind*step(.35,fract(sd*17.3))*uNight*(1.-fr); a=mix(rm,a,fr); }
    id=.7; rim=0.; }
  else if(vM==8||vM==26){ vec3 t=vT.rgb; a=sat(a*t,1.05)*.95; float cl=fbm(vP.xz*1.7+vP.y*1.3), lf=ns(vP.xy*17.+vP.z*9.)*.5+ns(vP.zy*23.+vP.x*13.)*.5; if(vM==26){ float far=smoothstep(.10,.42,length(fwidth(vUV))*2.); vec2 gg=vUV*1.75+vC.a*7.; vec2 gi=floor(gg), gf=fract(gg)-.5; float an=6.28*h1(gi+3.); gf=mat2(cos(an),sin(an),-sin(an),cos(an))*gf; float lfm=length(gf*vec2(1.,2.1)); al=length(vUV)>.98?0.:max(1.-smoothstep(.40,.50,lfm),step(length(vUV),.72)*far); if(al<.35) discard; al=1.; lf=mix(.20+.80*h1(gi+floor(vC.a*90.)),.5,far); }
    a*=mix(.62,1.28,cl)*mix(.70,1.28,lf); a=mix(a,a*vec3(1.35,1.15,.55),.35*smoothstep(.55,.8,fbm(vP.xz*.35+9.))); a=sat(a,1.-.35*uNight); id=.8; ink=0.; rim=0.; }
  else if(vM==27){ a=mix(vec3(.33,.27,.24),vec3(.50,.44,.38),cut(.5,ns(w*5.),.1)); id=.45; }
  else if(vM==9){ float k=1.-smoothstep(.04,.16,fu); a=sat(a,.95)*.92; a*=1.-.30*k*(1.-smoothstep(.02,.05,abs(fract(vUV.x/.3)-.5))); a*=mix(.82,1.06,fbm(vUV*vec2(1.8,.25))); id=.25; }
  else if(vM==10){ vec2 q1=w*.8+vec2(uTime*.12,uTime*.05), q2=w*2.3-vec2(uTime*.10,uTime*.16); vec2 dn=vec2(fbm(q1)-fbm(q1+vec2(.12,0.)),fbm(q1)-fbm(q1+vec2(0.,.12)))*2.2+vec2(ns(q2)-ns(q2+vec2(.1,0.)),ns(q2)-ns(q2+vec2(0.,.1)))*.7; N=normalize(vec3(dn.x*.6,1.,dn.y*.6)); vec3 R=reflect(-V,N); float fz=.04+.96*pow(1.-max(dot(N,V),0.),5.); a=vec3(.025,.075,.070); em=mix(uHorizon,uZenith,clamp(R.y*1.3,0.,1.))*fz+uSunCol*.9*pow(max(dot(R,uSunDir),0.),260.); id=.9; rim=0.; }
  else if(vM==11){ em=a*uNight*vC.a*2.5; }
  else if(vM==12){ a=sat(a*pow(vT.rgb,vec3(2.2)),1.12)*.95; gloss=1.; id=.12; }
  else if(vM==13){ float s=texture(uFont,vUV).r; a*=.86; al=clamp((s-.5)/max(fwidth(s),.004)+.5,0.,1.); if(al<.02) discard; em=a*.35*uNight; id=.1; ink=0.; rim=0.; }
  else if(vM==14){ vec2 b=w/vec2(.21,.105); b.x+=mod(floor(b.y),2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.015,.08,fw), j=1.-smoothstep(.03,.09+fw*4.,min(f.x*2.,min(f.y,1.-f.y))); a=mix(vec3(.34,.17,.12),vec3(.31,.27,.24),step(.5,ns(w*.03+20.)))*(1.-.50*j*k)*mix(1.,mix(.78,1.15,h1(floor(b))),k)*mix(.82,1.08,fbm(w*.7)); id=.55; }
  else if(vM==15){ a=sat(a,1.02)*.92; a*=mix(.84,1.06,fbm(vUV*.8)); a*=1.+.10*(ns(vUV*34.)-.5)*(1.-smoothstep(.01,.05,fu)); a=mix(a,a*vec3(.66,.67,.62),.60*smoothstep(.54,.80,fbm(vUV*vec2(2.1,.20)+8.))); id=.22; if(vC.a<.5) ink=0.; }
  else if(vM==17){ a=mix(vec3(.24,.22,.195),vec3(.36,.335,.30),fbm(w*.5)); a*=1.+.5*(h1(w*24.)-.5)*(1.-smoothstep(.01,.05,fw)); gloss=uWet*.35; a*=1.-.35*uWet; id=.52; }
  else if(vM==19) em=a*1.6;
  else if(vM==20){ float on=mod(vT.a,2.); em=vec3(1.,.93,.7)*on*mix(.35,1.8,uNight); a=vec3(.85,.88,.82); id=.14; gloss=.6; }
  else if(vM==21){ float on=mod(vT.a,2.), br=step(1.5,vT.a); em=vec3(1,.05,.02)*(on*.45+br*1.3); a=vec3(.60,.03,.02); id=.16; }
  else if(vM==22){ vec3 R=reflect(-V,N); float fz=.10+.90*pow(1.-max(dot(N,V),0.),4.); a=mix(vec3(.020,.026,.032),mix(uHorizon,uZenith,clamp(R.y*1.5+.1,0.,1.))*(R.y<.02?.30:.95),clamp(fz+.14,0.,.9)); id=.18; }
  else if(vM==24){ vec2 u=vUV; float p=box(vec2(.16,.08),vec2(.84,.46),u)+box(vec2(.16,.54),vec2(.84,.9),u), pi=box(vec2(.21,.105),vec2(.79,.435),u)+box(vec2(.21,.565),vec2(.79,.875),u), gl=box(vec2(.24,.60),vec2(.76,.86),u)*step(.35,vC.a); a=sat(a,1.05)*.95; a*=1.-.50*max(p-pi,0.); a=mix(a,vec3(.12,.28,.36),gl); em=vec3(1.,.62,.22)*gl*uNight*.5; id=.28; }
  else if(vM==28){ vec2 b=vUV/vec2(1.3,.15); b.x+=h1(vec2(floor(b.y),3.)); vec2 f=fract(b); float k=1.-smoothstep(.02,.09,fu), j=1.-smoothstep(.04,.10,min(min(f.y,1.-f.y),min(f.x,1.-f.x)*8.)); a=sat(a,.78)*.92*mix(.86,1.1,h1(floor(b)))*(1.-.4*j*k); a*=1.-.14*dabs(vUV,.7,.35,vec2(.38,.03))*k; id=.31; }
  else if(vM==29){ vec2 b=vUV/.42, f=fract(b); float k=1.-smoothstep(.03,.14,fu), j=1.-smoothstep(.02,.045,min(min(f.x,1.-f.x),min(f.y,1.-f.y))); a*=mix(.86,1.03,mod(floor(b.x)+floor(b.y),2.))*(1.-.3*j*k); id=.32; }
  else if(vM==30){ if(vC.a<.5){ float k=1.-smoothstep(.03,.12,fu); vec2 f=fract(vUV/.2); a*=1.-.10*step(vUV.y,1.2)*k*(1.-smoothstep(.03,.07,min(min(f.x,1.-f.x),min(f.y,1.-f.y)))); } else a*=mix(.93,1.05,step(.5,fract(vUV.x/.42)))*1.; a*=mix(.96,1.03,cut(.5,ns(vUV*1.3),.05)); id=.33; rim=0.; }
  else if(vM==31){ a*=mix(.9,1.07,cut(.5,ns(vUV*2.1),.06))*(1.-.12*dabs(vUV,.3,.4,vec2(.12,.05))); id=.34; }
  else if(vM!=25){ a=vT.rgb==vec3(1.)?a*.94:sat(a*vT.rgb,.86)*1.08; bool skin=vT.r>.25&&vT.g<vT.r*.86&&vT.g>vT.r*.55&&vT.b<vT.g*.92&&vT.b>vT.g*.55&&vC.a>.9; if(skin) a*=vec3(.80,.66,.60); bool hair=vC.a>.6&&vC.a<.8; if(vC.a<.5) ink=0.; else if(hair){ ink=.70; float ng=N.y+.05*sin(atan(vL.z,vL.x)*23.); a=mix(a*mix(.72,1.08,ns(vec2(atan(vL.z,vL.x)*16.,vL.y*9.))),a*2.1+.05,smoothstep(.50,.56,ng)*(1.-smoothstep(.62,.69,ng))*.75); } id=vT.rgb==vec3(1.)?.36:.1+.05*fract(dot(vT.rgb,vec3(3.1,5.7,9.3))); }
  else id=vT.rgb==vec3(1.)?.36:.08;

#endif
#ifdef SKINNED
  const bool moves=true;
#else
  bool moves=vM!=8&&vM!=26&&(vM==12||vT.rgb!=vec3(1.));
#endif
  if(uIndoor<.5&&vM==0&&!moves&&dist<.62) discard;                                       // signs and gutters give way rather than block the camera
  // scenery takes soft daylight with blue open shade and light bounced off the ground; people and cars get one clean cel edge
  bool leaf=vM==8||vM==26; float nl=dot(N,uSunDir), sh=nl>-.2||leaf?shadow(vP,leaf?uSunDir:N):0.; if(leaf) sh=mix(sh,1.,.12);
  sh*=1.-.70*smoothstep(.52,.68,fbm(w*.0050+uTime*.010))*smoothstep(.10,.5,uCloud);
  float lam=leaf?clamp(nl*.62+.38,0.,1.):max(nl,0.), lit=moves?smoothstep(.02,.10,nl)*smoothstep(.35,.65,sh)*mix(.80,1.,smoothstep(.1,.7,nl)):lam*sh;
  float ao=vM==0&&!moves?1.:mix(.80,1.,smoothstep(0.,1.,N.y*.5+.5)); vec3 amb=uAmbient*(1.-.25*uNight)+vec3(.035,.060,.120)*uNight, skyl=mix(amb*vec3(.62,.60,.58)+uSunCol*vec3(.050,.044,.034),amb*vec3(.80,.90,1.12),N.y*.5+.5)*ao;
  vec3 c=a*(skyl*(moves?1.18:.98)+uSunCol*vec3(.45,.43,.40)*lit); if(leaf) c+=a*vec3(1.1,1.2,.45)*uSunCol*.16*sh*pow(max(dot(-V,uSunDir),0.),3.);          // sun through the leaves
  if(skinny||moves&&vM==0&&vT.r>.25&&vT.g<vT.r*.86&&vT.g>vT.r*.55&&vT.b<vT.g*.92&&vT.b>vT.g*.55) c*=mix(vec3(1.16,.93,.88),vec3(1.),lit); c+=a*sheen*(uSunCol*.30*lit+amb*.55);          // skin stays warm in the shade
  float fr=1.-max(dot(N,V),0.); if(moves&&rim>0.) c+=a*(uSunCol*.16+amb*.25)*smoothstep(.62,.80,fr)*step(dist,60.)*smoothstep(-.3,.4,N.y+nl);
  if(gloss>0.){ vec3 H=normalize(V+uSunDir), R=reflect(-V,N); float car=vM==12?1.:0., fz=mix(.05,1.,pow(fr,4.)), s=pow(max(dot(N,H),0.),mix(90.,420.,car))*lit; vec3 env=mix(uHorizon,uZenith,clamp(R.y*1.4,0.,1.)); env=mix(env,vec3(.95,.97,1.)*max(uSunCol.r*.30,.05),car*.5*smoothstep(.46,.62,ns(R.xz*2.6+R.y*3.))*step(.05,R.y)); env=mix(env,vec3(.20,.20,.21)*(uSunCol*.3+amb),smoothstep(.04,-.04,R.y-car*.05*ns(vec2(atan(R.z,R.x)*5.,2.)))); c=mix(c,env,clamp(gloss*(fz+mix(.03,.17,car)),0.,.85)); c+=uSunCol*s*gloss*mix(.35,1.1,car); }
  if(uIndoor>.5){ // rooms: soft light falling from the ceiling, a little cooler low down
    vec3 day=mix(vec3(.98,.94,.87),vec3(.98,.78,.52),uNight)*mix(.92,.74,uNight); float t=mix(.60,.95,N.y*.5+.5)+.10*dot(N.xz,vec2(.6,.5)); c=a*day*t*mix(vec3(.88,.92,1.06),vec3(1.),smoothstep(.5,.9,t)); float sunk=max(dot(N,uSunDir),0.);
    if(sunk>.02) for(int i=0;i<uWinN;i++){ vec2 wd=uWinD[i].xy, wo=vec2(wd.y,-wd.x); float dn=dot(uSunDir.xz,wo); if(abs(dn)<.03) continue; float tt=dot(uWinC[i].xy-vP.xz,wo)/dn; if(tt<.05||tt>7.) continue; vec3 hp=vP+uSunDir*tt; float u=dot(hp.xz-uWinC[i].xy,wd), hw=uWinC[i].z, sf=.012+.006*tt; if(abs(u)>hw+sf||hp.y<uWinC[i].w-sf||hp.y>uWinD[i].z+sf) continue;
      float in_=(1.-smoothstep(hw-.06-sf,hw-.06+sf,abs(u)))*smoothstep(uWinC[i].w+.06-sf,uWinC[i].w+.06+sf,hp.y)*(1.-smoothstep(uWinD[i].z-.06-sf,uWinD[i].z-.06+sf,hp.y)); if(hw>.35) in_*=smoothstep(.022-sf*.6,.022+sf,abs(u)); if(in_<=0.) continue; c+=a*uSunCol*vec3(.42,.38,.31)*in_*(.35+.65*sunk)*shadow(hp+uSunDir*.8,uSunDir); break; } }
  if(uIndoor<.5) for(int i=0;i<uNL;i++){ vec3 L=uLP[i].xyz-vP; float d2=dot(L,L), r=uLP[i].w; if(d2>r*r) continue; float d=sqrt(d2); L/=d; float at=pow(1.-d2/(r*r),1.5);
    if(uLD[i].w>0.) at*=smoothstep(uLD[i].w,mix(uLD[i].w,1.,.4),dot(-L,uLD[i].xyz)); at*=leaf?.7:moves?smoothstep(-.05,.15,dot(N,L)):clamp(dot(N,L)*.85+.15,0.,1.); if(at<=0.) continue; float st=at; vec3 lc=uLC[i].rgb/max(max(uLC[i].r,max(uLC[i].g,uLC[i].b)),1e-3); c+=a*lc*st*.95*min(1.,uNight+.15); }
  c+=em; vec3 d=-V; float f=1.-exp(-pow(dist*uFog*1.9,1.15)); vec3 air=mix(uHorizon,uZenith,.22); air+=uSunCol*.10*pow(max(dot(d,uSunDir),0.),6.); c=mix(c,air,clamp(f,0.,1.)*.92);          // blue air between here and the hills
  o=vec4(c,al); vec3 G=normalize(vN); g=vec4(G.xy*.5+.5,id,ink*al); if(vM==13) g=vec4(G.xy*.5+.5,id,al); }
