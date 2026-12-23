in vec3 vP, vN, vL; in vec2 vUV; in vec4 vC; flat in int vM; flat in vec4 vT; out vec4 o;
uniform vec3 uEye,uSunDir,uSunCol,uZenith,uHorizon,uAmbient; uniform float uTime,uNight,uFog,uWet,uCloud; uniform mat4 uSM[3]; uniform sampler2DArrayShadow uShadow; uniform sampler2D uFont;
uniform int uNL; uniform vec4 uLP[28],uLC[28],uLD[28];
float h1(vec2 p){ uvec2 q=uvec2(ivec2(floor(p*16.)))*uvec2(1597334677u,3812015801u); uint n=(q.x^q.y)*1597334677u; n^=n>>15; n*=2246822519u; n^=n>>13; return float(n)*(1./4294967295.); }
float ns(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h1(i),h1(i+vec2(1,0)),f.x),mix(h1(i+vec2(0,1)),h1(i+1.),f.x),f.y); }
float box(vec2 a, vec2 b, vec2 p){ vec2 q=smoothstep(a-.012,a+.012,p)*(1.-smoothstep(b-.012,b+.012,p)); return q.x*q.y; }
float shadow(vec3 p, vec3 n){
  float d=distance(p,uEye); 
  for(int i=0;i<3;i++){
    float tx=i==0?.022:i==1?.08:.3; vec3 q=(uSM[i]*vec4(p+n*tx*2.2,1)).xyz; q.xy=q.xy*.5+.5; vec2 e=abs(q.xy-.5);
    if(max(e.x,e.y)<.49){ float s=0.; vec2 t=vec2(1./2048.); float b=.00006*(i+1);
      for(int x=-1;x<=1;x++)for(int y=-1;y<=1;y++) s+=texture(uShadow,vec4(q.xy+vec2(x,y)*t*1.1,i,q.z-b)); s/=9.;
      return i==2?mix(s,1.,smoothstep(.36,.49,max(e.x,e.y))):s; } }
  return 1.; }
void main(){
  vec3 N=normalize(vN), V=normalize(uEye-vP), a=pow(vC.rgb,vec3(2.2)), em=vec3(0); float rough=.95, spec=.0, dist=distance(vP,uEye), ao=1.; vec2 w=vP.xz; float al=1.;
  if(dot(N,V)<0. && vM!=8) N=-N;
  float fw=max(length(fwidth(w)),1e-4), fu=max(length(fwidth(vUV)),1e-4);           // pixel footprint, used to fade fine detail out before it aliases
  if(vM==1){ // English bricks: 225 x 75 mm courses with mortar
    vec2 b=vUV/vec2(.225,.075); float r=floor(b.y); b.x+=mod(r,2.)*.5; vec2 f=fract(b), id=floor(b); float k=1.-smoothstep(.012,.05,fu);
    float mo=max(1.-smoothstep(.0,.07,min(f.x,1.-f.x)),1.-smoothstep(.0,.16,min(f.y,1.-f.y))); a*=mix(1.,.74+.5*h1(id),k); a=mix(a,vec3(.36,.33,.29),mo*.6*k+.07*(1.-k)); a=mix(a,vec3(dot(a,vec3(.33))),.18)*(.86+.28*ns(vUV*.7));
    ao=mix(.62,1.,smoothstep(-.2,1.3,vUV.y)); }
  else if(vM==2){ vec2 b=vUV/vec2(.26,.3); float r=floor(b.y); b.x+=mod(r,2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.02,.12,fu); a*=mix(1.,(.72+.4*h1(floor(b)))*(.62+.38*smoothstep(0.,.22,f.y))*(.8+.2*smoothstep(0.,.08,min(f.x,1.-f.x))),k); a*=.8+.4*ns(vUV*.6); a=mix(a,vec3(.10,.12,.06),.16*smoothstep(.55,.95,ns(vUV*1.7+4.)*.6+ns(vUV*5.)*.4)); rough=.8; }
  else if(vM==3){ float g=mix(.5,h1(floor(w*70.)),1.-smoothstep(.006,.03,fw)); a=vec3(.062,.063,.067)*(.8+.4*g)*(.75+.5*ns(w*.23)); a=mix(a,vec3(.042),.45*smoothstep(.45,.85,ns(w*.09+9.)*.75+ns(w*.7)*.25)); 
    float pud=smoothstep(.45,.7,ns(w*.18+2.)); rough=mix(.9,mix(.35,.05,pud),uWet); spec=mix(.02,.5+.5*pud,uWet); a*=1.-uWet*.45; }
  else if(vM==4){ vec2 b=w/vec2(.6,.6); b.x+=mod(floor(b.y),2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.02,.1,fw); float j=1.-smoothstep(.0,.025,min(min(f.x,1.-f.x),min(f.y,1.-f.y))); a=vec3(.27,.265,.25)*mix(1.,.8+.35*h1(floor(b)),k)*(.8+.35*ns(w*.5)); a*=1.-j*.5*k; if(vC.a<.5) a=vec3(.33,.33,.31)*(.85+.25*ns(w*2.)); a*=1.-uWet*.35; rough=mix(.95,.4,uWet); spec=uWet*.3; }
  else if(vM==5||vM==23||vM==18){ float m=ns(w*.05),t=ns(w*.7),g=mix(.5,ns(w*vec2(46.,31.))*.65+ns(w*17.+3.)*.35,1.-smoothstep(.01,.07,fw)); a=mix(vec3(.075,.14,.032),vec3(.13,.17,.05),m*.7+t*.3); if(vM==23) a=mix(vec3(.09,.17,.035),vec3(.15,.2,.06),m); if(vM==18) a=mix(vec3(.05,.06,.02),vec3(.09,.065,.03),t); a*=.72+.5*g; a*=.85+.3*ns(w*3.); }
  else if(vM==6){ // window: a = random seed, rgb = frame colour
    vec2 u=vUV; float t=.055; float fr=1.-box(vec2(t),vec2(1.-t),u); fr=max(fr,box(vec2(.5-t*.5,0),vec2(.5+t*.5,1),u)); fr=max(fr,box(vec2(0,.70),vec2(1,.70+t),u)*step(.5,fract(vC.a*7.3))); 
    float cur=step(u.x,.17+.1*vC.a)+step(.83-.1*vC.a,u.x); vec3 cc=mix(vec3(.5,.45,.4),vec3(.3,.12,.1),step(.6,fract(vC.a*13.))); vec3 gl=mix(vec3(.018,.02,.024),cc*.4,min(cur,1.)*.8);
    float on=step(.45,fract(vC.a*31.7))*uNight; em=mix(vec3(1.,.62,.3),vec3(.95,.8,.6),fract(vC.a*5.))*on*mix(.9,.45,min(cur,1.))*(1.-fr)*(.55+.45*u.y); a=mix(gl,a,fr); spec=mix(.9,.05,fr); rough=mix(.04,.6,fr); }
  else if(vM==7){ // shop window: lit display behind glass
    vec2 u=vUV; float bay=fract(u.x/1.5); float fr=max(1.-smoothstep(.0,.03,min(bay,1.-bay)),max(1.-smoothstep(.03,.05,u.y),smoothstep(1.86,1.88,u.y))); vec2 c=floor(u*vec2(3.2,3.)); float it=h1(c+floor(vC.a*99.)); vec3 g=.5+.5*cos(6.28*(it+vec3(0,.33,.67))); 
    float sh=step(.3,fract(u.y*3.))*step(.25,h1(c+7.))*step(u.y,1.4); vec3 inside=mix(vec3(.10,.09,.08),mix(vec3(dot(g,vec3(.33))),g,.4)*.15,sh*.7); a=mix(inside,pow(vC.rgb,vec3(2.2)),fr); em=mix(vec3(.9,.78,.6),vC.rgb,.15)*(inside*5.)*(1.-fr)*mix(.12,.42,uNight); spec=mix(.8,.1,fr); rough=.05; }
  else if(vM==8){ float t=ns(vP.xz*1.9+vP.y*2.3), t2=ns(vP.xy*5.+vP.zz*3.); a*=vT.rgb*(.5+.75*t)*(.7+.5*t2); N=normalize(N+.55*(vec3(t2,ns(vP.zy*6.),t)-.5)); ao=.75+.25*N.y; }
  else if(vM==9){ float k=1.-smoothstep(.02,.12,fu); a*=1.-.28*k*smoothstep(.25,.5,abs(fract(vUV.x/.3)-.5)); a*=.85+.2*ns(vUV*vec2(.6,.12)); rough=.55; spec=.12; ao=mix(.7,1.,smoothstep(0.,2.,vUV.y)); }
  else if(vM==10){ vec2 r=vec2(ns(w*1.6+uTime*.5),ns(w*1.9-uTime*.4))-.5; N=normalize(vec3(r.x*.18,1,r.y*.18)); a=vec3(.035,.045,.03); rough=.05; spec=1.; }
  else if(vM==11){ em=a*uNight*vC.a*7.; a*=.6; }
  else if(vM==12){ a*=pow(vT.rgb,vec3(2.2)); a*=mix(.55,1.,smoothstep(.15,.6,vL.y)); rough=.12; spec=.55; }
  else if(vM==13){ float s=texture(uFont,vUV).r; al=clamp((s-.5)/max(fwidth(s),.004)+.5,0.,1.); if(al<.02) discard; em=a*.25*uNight; }
  else if(vM==14){ vec2 b=w/vec2(.2,.1); b.x+=mod(floor(b.y),2.)*.5; vec2 f=fract(b); float k=1.-smoothstep(.01,.05,fw); a=mix(vec3(.23,.12,.085),vec3(.2,.17,.15),step(.5,ns(w*.03+20.)))*mix(1.,.72+.5*h1(floor(b)),k)*(.8+.35*ns(w*.8)); a*=1.-.4*k*(1.-smoothstep(0.,.12,min(f.y,1.-f.y))); a*=1.-uWet*.35; }
  else if(vM==15){ float g=mix(.5,h1(floor(vUV*60.)),1.-smoothstep(.01,.04,fu)); a*=.88+.2*g; a*=.86+.2*ns(vUV*vec2(.8,.3)); ao=mix(.7,1.,smoothstep(-.2,1.3,vUV.y)); }
  else if(vM==16){ float k=ns(w*9.)*.6+ns(w*2.)*.4; a=mix(vec3(.07),a*.85,smoothstep(.18,.42,k)); }
  else if(vM==17){ a=vec3(.13,.128,.12)*(.75+.4*ns(w*.16))*(.88+.24*ns(w*3.)); a*=1.-uWet*.4; rough=mix(.95,.35,uWet); spec=uWet*.35; }
  else if(vM==19) em=a*4.;
  else if(vM==20){ float on=mod(vT.a,2.); em=vec3(1.,.95,.85)*on*mix(1.5,9.,uNight); a=vec3(.6); spec=.5; rough=.1; }
  else if(vM==21){ float on=mod(vT.a,2.), br=step(1.5,vT.a); em=vec3(1,.03,.015)*(on*.9+br*5.); a=vec3(.35,.02,.02); spec=.4; rough=.15; }
  else if(vM==22){ a=vec3(.012,.014,.016); rough=.03; spec=1.; }
  else if(vM==24){ vec2 u=vUV; float p=box(vec2(.16,.08),vec2(.84,.46),u)+box(vec2(.16,.54),vec2(.84,.9),u); float gl=box(vec2(.24,.60),vec2(.76,.86),u)*step(.35,vC.a); a*=1.-.25*p; a=mix(a,vec3(.04),gl); em=vec3(1.,.7,.4)*gl*uNight*.15; rough=.4; spec=.15; }
  else if(vM!=25) a*=vT.rgb;

  float nl=max(dot(N,uSunDir),0.), sh=nl>0.||vM==8?shadow(vP,N):0.; if(vM==8) nl=nl*.75+.18;
  // drifting cloud shadows
  sh*=1.-.45*smoothstep(.35,.7,ns(w*.0045+uTime*.012))*smoothstep(.15,.5,uCloud);
  vec3 sky=mix(vec3(.55,.5,.42)*uAmbient,uAmbient*1.15,N.y*.5+.5)*ao, c=a*(uSunCol*nl*sh+sky);
  vec3 R=reflect(-V,N), H=normalize(V+uSunDir); float fres=.04+.96*pow(1.-max(dot(N,V),0.),5.); 
  if(spec>0.){ vec3 env=mix(uHorizon,uZenith,smoothstep(0.,.7,R.y)); env=R.y<0.?mix(env,uAmbient*.18,smoothstep(0.,-.25,R.y)):env; if(vM==6||vM==7||vM==12||vM==22){ float sil=.12+.18*ns(vec2(atan(R.x,R.z)*9.,1.)); env=mix(env*.28,env,smoothstep(sil-.03,sil+.03,R.y)); }
    c=mix(c,env,fres*spec*(1.-rough*.8)); float pw=mix(900.,8.,sqrt(rough)); c+=uSunCol*sh*pow(max(dot(N,H),0.),pw)*(pw*.02+.15)*fres*spec*4.; }
  for(int i=0;i<uNL;i++){ vec3 L=uLP[i].xyz-vP; float d2=dot(L,L), r=uLP[i].w; if(d2>r*r) continue; float d=sqrt(d2); L/=d; float at=pow(1.-d2/(r*r),2.)/(1.+d2*.045);
    if(uLD[i].w>0.) at*=smoothstep(uLD[i].w,mix(uLD[i].w,1.,.92),dot(-L,uLD[i].xyz)); if(at<=0.) continue; vec3 lc=uLC[i].rgb*at; c+=a*lc*max(dot(N,L),vM==8?.25:0.); if(spec>0.) c+=lc*pow(max(dot(N,normalize(L+V)),0.),mix(300.,12.,rough))*spec*.6; }
  c+=em;
  vec3 d=-V; float f=1.-exp(-pow(dist*uFog,1.25)); c=mix(c,mix(uHorizon,uZenith,pow(1.-exp(-max(d.y,0.)*3.2),.8))+uSunCol*pow(max(dot(d,uSunDir),0.),12.)*.045,f);
  o=vec4(c,al); }
