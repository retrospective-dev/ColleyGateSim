in vec3 vP, vN, vL; centroid in vec3 vQ; in vec2 vUV; in vec4 vC; flat in int vM; flat in vec4 vT; layout(location=0) out vec4 o; layout(location=1) out vec4 g;
uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uTime,uNight,uFog,uWet,uCloud; uniform mat4 uSM[3]; uniform sampler2DArrayShadow uShadow; uniform sampler2D uFont,uAlb; uniform int uTexOn;
uniform int uNL; uniform vec4 uLP[28],uLC[28],uLD[28];
// Painted cel look: every material is a flat colour plus a few brush marks. Outlines are added in post.frag from the depth, normal and id written here.
// Ways into buildings: boxes cut out for open doors, and the outline of the one building that can be seen into.
uniform int uCutN,uPolyN; uniform vec4 uCutC[8],uCutD[8],uPoly[64],uPolyY; uniform float uIndoor;
bool gone(vec3 p,bool ground){
  if(!ground) for(int i=0;i<uCutN;i++){ vec2 q=p.xz-uCutC[i].xy, d=uCutD[i].xy; if(abs(dot(q,d))<uCutC[i].z&&dot(q,vec2(-d.y,d.x))<.38&&dot(q,vec2(-d.y,d.x))>-.45&&p.y>uCutD[i].z&&p.y<uCutD[i].w) return true; }
  if(uPolyN<3||p.y<uPolyY.x||p.y>uPolyY.y) return false;
  float d=1e9; bool in_=false; for(int i=0,j=uPolyN-1;i<uPolyN;j=i++){ vec2 a=uPoly[i].xy,b=uPoly[j].xy,e=b-a,w=p.xz-a,q=w-e*clamp(dot(w,e)/max(dot(e,e),1e-6),0.,1.); d=min(d,dot(q,q)); if((a.y>p.z)!=(b.y>p.z)&&p.x<(b.x-a.x)*(p.z-a.y)/(b.y-a.y)+a.x) in_=!in_; }
  if(in_&&d>.0004) return true; if(uPolyY.z<.5||ground) return false; float r=(vM==6||vM==7)?.75:.14; return d<r*r; }
float h1(vec2 p){ uvec2 q=uvec2(ivec2(floor(p*16.)))*uvec2(1597334677u,3812015801u); uint n=(q.x^q.y)*1597334677u; n^=n>>15; n*=2246822519u; n^=n>>13; return float(n)*(1./4294967295.); }
float ns(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h1(i),h1(i+vec2(1,0)),f.x),mix(h1(i+vec2(0,1)),h1(i+1.),f.x),f.y); }
float crisp(vec2 a, vec2 b, vec2 p, vec2 f){ vec2 q=clamp((p-a)/f+.5,0.,1.)*clamp((b-p)/f+.5,0.,1.); return q.x*q.y; }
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
// short dashes of paint scattered over the ground
float dabs(vec2 w,float cell,float dens,vec2 sz){ vec2 id=floor(w/cell); float r=h1(id+31.); vec2 f=fract(w/cell)-.5-(vec2(h1(id+3.),h1(id+9.))-.5)*.4; f.x+=f.y*(r-.5)*1.6; return step(r,dens)*(1.-smoothstep(.7,1.,length(f/sz))); }
#ifdef SKINNED
flat in vec4 vA,vB;   // A: blink, expression, mouth, where the eyes look. B: eye colour. The hair colour is packed in the tint's alpha.
// A face drawn like a cartoonist would: flat shapes with clean edges, in metres on the front of the head.
vec3 face(vec3 skin,out float line){
  line=0.; vec2 f=vec2(vL.x,vL.y-1.612); if(vL.z>-.03) return skin; float w=max(length(fwidth(f))*.75,1e-5), side=f.x<0.?-1.:1.; int ex=int(vA.y+.5); vec3 ink=vec3(.012,.008,.014), c=skin;
  #define IN(d) (1.-smoothstep(-w,w,(d)))
  float pk=vT.a; vec3 hair=pow(vec3(mod(pk,256.),mod(floor(pk/256.),256.),floor(pk/65536.))/255.,vec3(1.)); vec3 brow=min(hair*.62,vec3(.22,.16,.12));
  vec2 ck=(vec2(abs(f.x),f.y)-vec2(.066,-.040))/vec2(.024,.013); c=mix(c,skin*vec3(1.05,.74,.70),.40*IN((length(ck)-1.)*.013));
  // eyes
  vec2 e=vec2(abs(f.x)-.0505,f.y-.006), r=vec2(.0275,.0310); if(ex==3) r.y*=1.12; float x=clamp(e.x/r.x,-1.25,1.25), open=1.-vA.x; if(ex==2) open*=.80; if(ex==4) open=0.; if(ex==5) open*=.78;
  float top=r.y*(.92*(1.-.62*x*x*x*x-.16*x*x)+.10*x)*open-r.y*.30*(1.-open); if(ex==5) top+=.006*x; float bot=-r.y*.84*(1.-.70*x*x*x*x-.14*x*x)*mix(.40,1.,open), ends=(abs(e.x)-r.x)*.9;
  float inside=max(max(e.y-top,bot-e.y),ends);
  if(open>.12){ c=mix(c,vec3(.93,.93,.90),IN(inside)); c=mix(c,vec3(.60,.64,.74),IN(max(inside,-(e.y-top)-.0065)));
    vec2 i=vec2(f.x*side-.0490,e.y+.0005)-vec2(vA.w*side*.007,0.); float ir=ex==3?.0135:.0195; float di=length(i*vec2(1.10,.92))-ir; c=mix(c,ink,IN(max(di,inside))); vec3 ec=pow(vB.rgb,vec3(1.35)); c=mix(c,mix(ec*1.55,ec*.55,smoothstep(-.35*ir-w,-.35*ir+w,i.y)),IN(max(di+.0030,inside)));
    c=mix(c,ink,IN(max(length(i*vec2(1.15,.9))-ir*.46,inside))); c=mix(c,vec3(1.),IN(max(length(vec2(i.x*side,i.y)-vec2(-.0055,.0085))-.0052,inside+.001))); c=mix(c,vec3(1.),IN(max(length(vec2(i.x*side,i.y)-vec2(.0065,-.0085))-.0024,inside+.001))); }
  float lash=max(abs(e.y-top-.0016)-(.0026+.0018*smoothstep(-.6,1.,x)),(abs(e.x-.002)-r.x-.0030)); c=mix(c,ink,IN(lash)); if(open>.12) c=mix(c,ink,.75*IN(max(abs(e.y-bot)-.0010,max(ends,-e.x-.004))));
  if(open>.5) c=mix(c,skin*vec3(.70,.50,.48),.8*IN(max(abs(e.y-top-.0098-.02*x*x*r.y)-.0008,abs(e.x)-r.x*.72)));
  // brows
  float a0=ex==3?.0125:ex==5?-.0105:ex==2?.0060:0., a1=ex==3?-.004:ex==5?.0040:ex==2?.0040:0., t=clamp((abs(f.x)-.0205)/.0560,0.,1.); vec2 b=vec2(abs(f.x)-(.0205+.0560*t),f.y-.0505-mix(a0,a1,t)-.0085*sin(t*2.6)); c=mix(c,brow,IN(length(b)-mix(.0056,.0018,t*t)));
  // mouth
  vec2 m=vec2(f.x,f.y+.0665); vec3 lip=skin*vec3(.46,.24,.24), in_=vec3(.16,.02,.03); float op=vA.z;
  if(ex==2||op>.05){ float W=.0235+.004*step(1.5,float(ex)), H=ex==2?.0165*max(op,.75):.0145*op; float tp=.0040+.10*abs(m.x)*float(ex==2), bt=tp-H*(1.-m.x*m.x/(W*W)); float d=max(max(m.y-tp,bt-m.y),abs(m.x)-W); c=mix(c,ink,IN(d-.0014)); c=mix(c,in_,IN(d)); c=mix(c,vec3(.95,.94,.90),IN(max(d,tp-.0046-m.y))); c=mix(c,vec3(.72,.24,.24),IN(max(d,length((m-vec2(0.,bt))*vec2(.6,1.))-.0062))); }
  else if(ex==3){ float d=length(m*vec2(1.25,.85)+vec2(0.,.003))-.0105; c=mix(c,ink,IN(d-.0014)); c=mix(c,in_,IN(d)); }
  else if(ex==5){ float cy=-.10*abs(m.x), d=max(abs(m.y-cy+.001)-.0048,abs(m.x)-.0215); c=mix(c,ink,IN(d-.0014)); c=mix(c,vec3(.93,.92,.88),IN(d)); c=mix(c,ink,IN(max(abs(m.y-cy+.001)-.0006,d))); c=mix(c,ink,IN(max(abs(fract(m.x/.0086)-.5)*.0086-.0005,d))); }
  else { float cy=(ex==4?-.10:.13)*abs(m.x)-.0012, d=max(abs(m.y-cy)-.0014*(1.-.35*abs(m.x)/.020),abs(m.x-.0015)-.0200); c=mix(c,lip*.5,IN(d)); c=mix(c,skin*vec3(.80,.60,.58),.8*IN(length((m+vec2(0.,.0105))*vec2(.42,1.))-.0026)); }
  return c; }
#endif
void main(){
  vec3 N=normalize(vN), V=normalize(uEye-vP), a=pow(vC.rgb,vec3(2.2)), em=vec3(0); float dist=distance(vP,uEye), gloss=0., al=1., ink=1., id=.1, soft=0., rim=1.; vec2 w=vP.xz;
  if(uCutN+uPolyN>0&&gone(vQ,vM==3||vM==4||vM==5||vM==10||vM==14||vM==16||vM==17||vM==18||vM==23||vM==27)) discard;
  if(uPolyN>0&&uPolyY.z>.5&&dist<40.&&abs(dot(N,V))<.045&&abs(N.y)>.7) discard; // ground seen edge-on through the room
  if(uTexOn==1){ vec4 t=texture(uAlb,vUV); if(t.a<.4) discard; a*=t.rgb; }
  if(dot(N,V)<0.) N=-N;
  float fw=max(length(fwidth(w)),1e-4), fu=max(length(fwidth(vUV)),1e-4);
  float brush=ns(vec2(dot(vP,vec3(.9,.5,.35)),dot(vP,vec3(-.3,2.2,.8)))*.9);                 // broad strokes that follow no texture seam
  if(vM==1){ a=sat(a,1.18)*1.4; vec2 b=vUV/vec2(.36,.135); float r=floor(b.y); b.x+=mod(r,2.)*.5; vec2 f=fract(b), q=floor(b); float k=1.-smoothstep(.03,.11,fu), patchy=cut(.56,ns(vUV*.55+7.),.02), one=step(.9,h1(q+5.));
    float mo=max(1.-smoothstep(.05,.10,min(f.x,1.-f.x)),1.-smoothstep(.12,.2,min(f.y,1.-f.y))); a*=mix(1.,mix(1.,.62,mo),patchy*k); a*=1.-.2*one*(1.-mo)*k; a*=mix(.9,1.06,cut(.5,ns(vUV*vec2(.3,.8)),.05)); id=.2; }
  else if(vM==2){ a=sat(a,1.6)*1.5; vec2 b=vUV/vec2(.42,.46); float r=floor(b.y); b.x+=mod(r,2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.05,.2,fu), e=f.y-.24*pow(abs(f.x-.5)*2.,2.5); a*=1.-.42*k*(1.-smoothstep(.0,.10,abs(e-.02))); a*=1.+.22*(step(.82,h1(floor(b)))-.5*step(h1(floor(b)+3.),.2))*k; a*=mix(.88,1.08,cut(.5,ns(vUV*vec2(.25,.9)),.05)); id=.3; }
  else if(vM==3||vM==16){ vec3 rd=vec3(.200,.205,.225); rd*=mix(.86,1.1,cut(.5,ns(w*.21)*.65+ns(w*1.1)*.35,.03)); rd*=1.-.16*dabs(w,1.7,.22,vec2(.42,.05)); id=.4;
    if(vM==16){ float k=ns(w*7.)*.6+ns(w*2.)*.4; a=mix(rd,a*.95,cut(.24,k,.05)); ink=0.; } else a=rd; gloss=uWet*.6*cut(.5,ns(w*.18+2.),.04); }
  else if(vM==4){ vec2 b=w/.75; b.x+=mod(floor(b.y),2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.03,.14,fw), j=1.-smoothstep(.012,.035,min(min(f.x,1.-f.x),min(f.y,1.-f.y))); a=vec3(.60,.53,.42)*mix(.92,1.06,cut(.5,h1(floor(b)),.3)); a*=1.-.38*j*k*step(.34,ns(w*.9)); if(vC.a<.5) a=vec3(.68,.64,.55); a*=1.-uWet*.25; gloss=uWet*.25; id=.5; }
  else if(vM==5||vM==23||vM==18){ float m=ns(w*.05)*.6+ns(w*.31)*.4; vec3 c0=vec3(.17,.41,.08), c1=vec3(.33,.57,.11); if(vM==23){ c0=vec3(.32,.48,.10); c1=vec3(.52,.60,.15); } if(vM==18){ c0=vec3(.07,.21,.07); c1=vec3(.14,.29,.08); }
    a=mix(c0,c1,cut(.5,m,.015)); a=mix(a,c1*1.25,.75*cut(.70,m+.05*ns(w*2.),.01)); float k=1.-smoothstep(.02,.10,fw); a*=1.+k*(.30*dabs(w+3.,.8,.5,vec2(.05,.30))-.24*dabs(w,.65,.45,vec2(.05,.34))); id=.6; rim=0.; }
  else if(vM==6||vM==7){ // flat painted glass: sky colour, two diagonal shines, chunky frame
    vec3 px=dFdx(vP),py=dFdy(vP); vec2 ux=dFdx(vUV),uy=dFdy(vUV); float dt=ux.x*uy.y-uy.x*ux.y; vec3 T=normalize(cross(vec3(0,1,0),N)); vec2 S=vec2(1); if(vM==6){ dt=abs(dt)<1e-12?1e-12:dt; S=clamp(vec2(length((px*uy.y-py*ux.y)/dt),length((py*ux.x-px*uy.x)/dt)),.2,6.); S=round(S*20.)/20.; }
    float sd=vC.a, aa=max(fwidth(vUV.x*S.x),.004); a=sat(a,1.35);
    if(vM==6){ vec2 m=vUV*S, e=min(m,S-m); float t=.075, fr=1.-smoothstep(t-aa,t+aa,min(e.x,e.y)), n=S.x>1.22?3.:S.x>.72?2.:1., c=abs(fract(vUV.x*n+.5)-.5)/n*S.x; if(n>1.) fr=max(fr,1.-smoothstep(.04-aa,.04+aa,c)); fr=max(fr,step(.5,fract(sd*7.3))*(1.-smoothstep(.03-aa,.03+aa,abs(m.y-S.y*.70)))); float ln=(1.-smoothstep(t,t+aa*2.+.012,min(e.x,e.y)))*(1.-fr);
      float cu=max(step(vUV.x,.17+.06*sin(vUV.y*3.+sd*9.)),step(.83-.06*sin(vUV.y*3.+sd*5.),vUV.x)); vec3 cc=mix(vec3(.80,.72,.55),mix(vec3(.62,.13,.10),vec3(.14,.30,.52),step(.5,fract(sd*41.))),step(.5,fract(sd*13.)));
      float di=m.x+m.y*.8+sd*2., sh=step(.62,fract(di*.62))*step(fract(di*.62),.80)+step(.86,fract(di*.62))*step(fract(di*.62),.90); vec3 gl=mix(vec3(.10,.24,.34),vec3(.20,.42,.52),vUV.y); gl=mix(gl,cc*.75,cu); gl=mix(gl,vec3(.72,.90,.94),sh*.55);
      float on=step(.45,fract(sd*31.7))*uNight; em=mix(vec3(1.,.62,.22),cc*vec3(1.,.55,.2),cu*.6)*on*(1.-fr)*.95; a=mix(mix(gl,vec3(.03),ln*.7),a,fr); }
    else { vec3 v=vec3(dot(V,T),V.y,max(dot(V,N),.06)); vec2 sl=v.xy/v.z; float bay=abs(fract(vUV.x/1.5+.5)-.5)*1.5; float fr=max(1.-smoothstep(.035-aa,.035+aa,bay),max(1.-smoothstep(.05,.06,vUV.y),smoothstep(1.84,1.85,vUV.y))); fr=max(fr,1.-smoothstep(.02-aa,.02+aa,abs(vUV.y-1.42)));
      vec2 d1=vUV-sl*.45; float cx=floor(d1.x*2.2), it=h1(vec2(cx,floor(sd*99.))), bh=.22+.42*it; vec2 bf=vec2(fract(d1.x*2.2),d1.y/bh); float inb=step(bf.y,1.)*step(0.,bf.y)*step(.1,bf.x)*step(.22,it), be=inb*(1.-step(.16,bf.x)*step(bf.x,.95)*step(.05,bf.y)*step(bf.y,.93)); vec3 bc=.55+.45*cos(6.28*(it*3.+vec3(0,.33,.67))); bc=sat(bc*bc,.7);
      vec2 d2=vUV-sl*3.2; vec2 q=vec2(d2.x*2.6,(d2.y+.42)*2.2), qi=floor(q), qf=fract(q); float k=h1(qi+floor(sd*50.)); vec3 pc=.55+.45*cos(6.28*(k*2.+vec3(0,.33,.67))); vec3 rm=mix(vec3(.50,.36,.20),sat(pc*pc,.6)*.8,step(.14,qf.y)*step(qf.y,.3+.55*k)*step(.08,qf.x)*step(.15,k)); rm=d2.y<-.42?vec3(.34,.22,.13):d2.y>1.9?vec3(.85,.78,.60):rm; rm*=.62;
      rm=mix(rm,bc,inb); rm*=1.-.8*be; float di=vUV.x+vUV.y*.8+sd*2., sh=step(.68,fract(di*.36))*step(fract(di*.36),.80)+step(.84,fract(di*.36))*step(fract(di*.36),.87); rm=mix(rm,vec3(.75,.92,.95),sh*.34); em=rm*vec3(1.,.8,.5)*uNight*(1.-fr)*1.1; a=mix(rm,a,fr); }
    id=.7; rim=0.; }
  else if(vM==8||vM==26){ vec3 t=pow(vT.rgb,vec3(1.)); a=sat(a*t,1.3)*1.8; if(vM==8&&vT.a>2.5) a=mix(vec3(.93,.42,.46),vec3(1.05,.72,.70),cut(.5,ns(vL.xz*1.3+vL.y),.10))*mix(.9,1.1,vT.r-.5); if(vM==26){ vec2 gg=(vUV+vC.a*3.)*3.1; if(length(vUV)>1.02||length(fract(gg)-.5)>.45) discard; } soft=(ns(vP.xz*2.6+vP.y*1.7)*.6+ns(vP.xy*5.3+vP.zz*2.)*.4-.5)*.85; a=sat(a,1.-.45*uNight); id=.8; ink=.78; rim=0.; }
  else if(vM==27){ a=mix(vec3(.33,.27,.24),vec3(.50,.44,.38),cut(.5,ns(w*5.),.1)); id=.45; }
  else if(vM==9){ float k=1.-smoothstep(.04,.16,fu); a=sat(a,1.3)*1.1; a*=1.-.35*k*(1.-smoothstep(.03,.06,abs(fract(vUV.x/.3)-.5))); id=.25; }
  else if(vM==10){ vec2 p=w*.42+vec2(uTime*.05,sin(uTime*.3+w.x*.3)*.06); vec2 i=floor(p),f=fract(p); float d1=9.,d2=9.; for(int x=-1;x<2;x++)for(int y=-1;y<2;y++){ vec2 c=vec2(x,y), r=c+.5+.38*sin(uTime*.6+6.28*vec2(h1(i+c),h1(i+c+17.)))-f; float d=dot(r,r); if(d<d1){ d2=d1; d1=d; } else if(d<d2) d2=d; } float e=sqrt(d2)-sqrt(d1); a=mix(vec3(.03,.30,.55),vec3(.05,.42,.66),cut(.5,ns(w*.3),.05)); a=mix(a,vec3(.88,.97,.98),1.-smoothstep(.05,.09,e)); id=.9; rim=0.; }
  else if(vM==11){ em=a*uNight*vC.a*2.5; }
  else if(vM==12){ a=sat(a*pow(vT.rgb,vec3(2.2)),1.45)*1.25; gloss=1.; id=.12; }
  else if(vM==13){ float s=texture(uFont,vUV).r; al=clamp((s-.5)/max(fwidth(s),.004)+.5,0.,1.); if(al<.02) discard; em=a*.35*uNight; id=.1; ink=0.; rim=0.; }
  else if(vM==14){ vec2 b=w/vec2(.42,.21); b.x+=mod(floor(b.y),2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.02,.09,fw), j=1.-smoothstep(.04,.10,min(f.x,min(f.y,1.-f.y))); a=mix(vec3(.50,.24,.15),vec3(.44,.36,.30),step(.5,ns(w*.03+20.)))*(1.-.35*j*k*step(.42,ns(w*.8)))*mix(.92,1.06,step(.5,h1(floor(b)))); id=.55; }
  else if(vM==15){ a=sat(a,1.5)*1.12; a*=mix(.93,1.04,cut(.52,ns(vUV*vec2(.35,1.1)),.04)); a*=1.-.18*dabs(vUV,1.3,.25,vec2(.36,.035)); id=.22; if(vC.a<.5) ink=0.; }
  else if(vM==17){ a=vec3(.42,.38,.34)*mix(.88,1.06,cut(.5,ns(w*.16)*.6+ns(w*.9)*.4,.03)); a*=1.-.18*dabs(w,1.4,.3,vec2(.4,.05)); gloss=uWet*.25; id=.52; }
  else if(vM==19){ if(vT.rgb==vec3(1.)) em=a*1.6; else { em=a*vT.rgb*.62; a*=vT.rgb*.25; } }
  else if(vM==20){ float on=mod(vT.a,2.); em=vec3(1.,.93,.7)*on*mix(.35,1.8,uNight); a=vec3(.85,.88,.82); id=.14; gloss=.6; }
  else if(vM==21){ float on=mod(vT.a,2.), br=step(1.5,vT.a); em=vec3(1,.05,.02)*(on*.45+br*1.3); a=vec3(.60,.03,.02); id=.16; }
  else if(vM==22||vM==32){ float di=fract((vL.z*1.1+vL.y*1.2+vL.x*.6)*.75), sh=step(.60,di)*step(di,.76)+step(.82,di)*step(di,.86); a=mix(vec3(.06,.15,.22),vec3(.13,.29,.38),cut(1.2,vL.y,.15)); a=mix(a,vec3(.62,.85,.90),sh*.6); id=.18; if(vM==32){ if(sh<.5) discard; a=vec3(.80,.93,.95); ink=0.; } }
  else if(vM==24){ vec2 u=vUV, fu2=max(fwidth(u),1e-5); float p=crisp(vec2(.16,.08),vec2(.84,.46),u,fu2)+crisp(vec2(.16,.54),vec2(.84,.9),u,fu2), pi=crisp(vec2(.185,.092),vec2(.815,.448),u,fu2)+crisp(vec2(.185,.552),vec2(.815,.888),u,fu2), gl=crisp(vec2(.225,.575),vec2(.775,.865),u,fu2)*step(.35,vC.a); a=sat(a,1.45)*1.15; a*=1.-.55*max(p-pi,0.); a=mix(a,vec3(.12,.28,.36),gl); em=vec3(1.,.62,.22)*gl*uNight*.5; id=.28; }
  else if(vM==28){ vec2 b=vUV/vec2(1.3,.15); b.x+=h1(vec2(floor(b.y),3.)); vec2 f=fract(b); float k=1.-smoothstep(.02,.09,fu), j=1.-smoothstep(.04,.10,min(min(f.y,1.-f.y),min(f.x,1.-f.x)*8.)); a=sat(a,1.3)*mix(.86,1.1,h1(floor(b)))*(1.-.4*j*k); a*=1.-.14*dabs(vUV,.7,.35,vec2(.38,.03))*k; id=.31; }
  else if(vM==29){ vec2 b=vUV/.42, f=fract(b); float k=1.-smoothstep(.03,.14,fu), j=1.-smoothstep(.02,.045,min(min(f.x,1.-f.x),min(f.y,1.-f.y))); a*=mix(.86,1.03,mod(floor(b.x)+floor(b.y),2.))*(1.-.3*j*k); id=.32; }
  else if(vM==30){ if(vC.a<.5){ float k=1.-smoothstep(.03,.12,fu); vec2 f=fract(vUV/.2); a*=1.-.10*step(vUV.y,1.2)*k*(1.-smoothstep(.03,.07,min(min(f.x,1.-f.x),min(f.y,1.-f.y)))); } else a*=mix(.93,1.05,step(.5,fract(vUV.x/.42)))*(1.-.10*dabs(vUV,.6,.4,vec2(.05,.30))); a*=mix(.96,1.03,cut(.5,ns(vUV*1.3),.05)); id=.33; rim=0.; }
  else if(vM==31){ a*=mix(.9,1.07,cut(.5,ns(vUV*2.1),.06))*(1.-.12*dabs(vUV,.3,.4,vec2(.12,.05))); id=.34; }
#ifdef SKINNED
  else if(vM==33||vM==34){ a=vT.rgb; if(vM==33){ float l; a=face(a,l); } a=sat(a,1.12)*1.08; }
#endif
  else if(vM!=25){ a=sat(a*vT.rgb,1.3)*1.12; if(vC.a<.5) ink=0.; id=.1+.05*fract(dot(vT.rgb,vec3(3.1,5.7,9.3))); }
  else id=.08;

#ifdef SKINNED
  id=vC.a; ink=1.;
#endif
  // clean flat colour, a second tone in big shapes, and a few scratches of ink where a surface has been knocked about
  bool moves=vM==12||vT.rgb!=vec3(1.); vec2 bq=moves?vec2(vL.x+vL.z,vL.y):abs(N.y)>.6?w:vec2(dot(w,normalize(vec2(-N.z,N.x)+1e-5)),vP.y); float bf=max(length(fwidth(bq)),1e-5), near_=1.-smoothstep(.012,.05,bf);
  bool flat_=vM==6||vM==7||vM==8||vM==10||vM==11||vM==13||vM==19||vM==22||vM==32||vM==26||(vM==0&&moves);
#ifdef SKINNED
  moves=flat_=true;
#endif
  if(vM!=13&&vM!=19&&vM!=11) a=sat(a,a.r>a.g*1.6&&!moves?.86:1.08); if(!flat_){ a*=mix(.94,1.06,cut(.5,ns(bq*.42)*.6+ns(bq*1.4+9.)*.4,.02)); float g1=dabs(bq,1.35,.26,vec2(.30,.011)), g2=dabs(bq*mat2(.8,.6,-.6,.8)+5.,.9,.16,vec2(.22,.010)); a*=1.-near_*(moves?.0:.24)*max(g1,g2); }
  if(uIndoor<.5&&vM==0&&!moves&&dist<.62) discard;                                       // signs and gutters give way rather than block the camera
  // light in two flat tones; the edge between them wobbles like a loaded brush
  float wob=(brush-.5)*.16+soft, nl=dot(N,uSunDir), sh;
#ifdef SKINNED
  wob*=.15; sh=nl>-.2?shadow(vP+uSunDir*.32,N):0.;   // people take the shadows of things around them, not blots of their own
#else
  sh=nl>-.2?shadow(vP,N):0.;
#endif
   if(vM==8||vM==26) sh=mix(sh,1.,.35);
  sh*=1.-.75*cut(.60,ns(w*.0045+uTime*.012),.02)*smoothstep(.15,.5,uCloud);
  float lit=cut(.10,nl+wob,.025)*cut(.5,sh+wob*.5,.10), hi=(vM==8)?cut(.62,nl+wob,.03)*lit:0.;
  vec3 amb=uAmbient*.92+vec3(.05,.085,.17)*uNight, dark=amb*mix(vec3(.88,.86,1.02),vec3(1.06),cut(.0,N.y+.2,.3)), bright=amb*.5+uSunCol*.245;
  vec3 shade_=vec3(.95,.93,.98);
#ifdef SKINNED
  if(vM>=33) shade_=vec3(1.10,.90,.90);
#endif
  vec3 c=a*mix(dark*shade_,bright*1.06,lit); c*=1.+.32*hi;
  if(!flat_&&!moves&&uIndoor<.5){ // comic hatching inside the shade, always a few pixels apart, strongest near its edge
    float lv=floor(log2(1./(bf*11.))), k=exp2(lv), x=(bq.x*.8+bq.y)*k+.35*ns(bq*k*.25), l=abs(fract(x)-.5), len=ns(vec2(floor(x)*3.7,(bq.x-bq.y)*k*.10)), wd=.10*smoothstep(.40,.62,len), edge_=1.-smoothstep(.0,.34,abs(sh-.45))*.40; c*=1.-.30*(1.-lit)*edge_*(1.-smoothstep(wd-.05,wd+.05,l))*step(.001,wd)*(1.-smoothstep(25.,70.,dist)); }
  float fr=1.-max(dot(N,V),0.); if(rim>0.&&(vM==0||vM==12||vM==25||vM>=33)) c+=a*(uSunCol*.10+amb*.22)*cut(.70,fr,.03)*step(dist,60.)*cut(-.1,N.y,.1);
  if(gloss>0.){ vec3 H=normalize(V+uSunDir); float s=cut(.965,dot(N,H),.004)*lit; c=mix(c,vec3(1.)*max(bright.r,.25),s*gloss*.9); vec3 R=reflect(-V,N); c=mix(c,mix(uHorizon,uZenith,.35),gloss*(vM==12?.10:.30)*cut(.32,R.y+(brush-.5)*.12,.02)*step(.15,fr)); }
  if(uIndoor>.5){ // rooms: a warm steady light in three flat tones, brighter by day
    vec3 day=mix(vec3(1.,.93,.82),vec3(.98,.80,.55),uNight)*mix(.98,.80,uNight); float t=N.y>.5?.94:N.y<-.5?.98:mix(.72,.90,cut(.0,dot(N.xz,vec2(.8,.6))+wob,.03)); c=a*day*t*mix(vec3(.93,.92,1.04),vec3(1.),cut(.6,t,.1)); }
  vec3 ls=vec3(0.); if(uIndoor<.5) for(int i=0;i<uNL;i++){ vec3 L=uLP[i].xyz-vP; float d2=dot(L,L), r=uLP[i].w; if(d2>r*r) continue; float d=sqrt(d2); L/=d; float at=pow(1.-d2/(r*r),1.5);
    if(uLD[i].w>0.) at*=smoothstep(uLD[i].w,mix(uLD[i].w,1.,.4),dot(-L,uLD[i].xyz)); at*=step(0.,dot(N,L)+.12); if(at<=0.) continue; at+=wob*.5*at; float st=cut(.10,at,.02)*.34+cut(.32,at,.025)*.33+cut(.62,at,.03)*.33; vec3 lc=uLC[i].rgb/max(max(uLC[i].r,max(uLC[i].g,uLC[i].b)),1e-3); ls+=lc*st*uLC[i].a; }
  // however many lamps overlap, together they are never brighter than one good light
  ls*=1./max(1.,max(ls.r,max(ls.g,ls.b))); c+=a*ls*.9*min(1.,uNight+.15); c=min(c,vec3(1.15)); c+=min(em,vec3(1.6)); vec3 d=-V; float f=1.-exp(-pow(dist*uFog*1.25,1.35)); f=mix(f,floor(f*9.+brush)/9.,.35); c=mix(c,mix(uHorizon,uZenith,pow(1.-exp(-max(d.y,0.)*3.2),.8)*.8),clamp(f,0.,1.)*.95);
  if(any(isnan(c))||any(isinf(c))) c=uHorizon;
  o=vec4(c,al); vec3 G=normalize(vN); g=vec4(G.xy*.5+.5,id,ink*al); if(vM==13) g=vec4(G.xy*.5+.5,id,al); }
