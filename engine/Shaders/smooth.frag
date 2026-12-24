in vec2 vUV; out vec4 o; uniform sampler2D uTex; uniform vec2 uSize;
// Takes the stairs out of every inked edge: finds which way an edge runs, walks along it both ways to its ends, and slides the sample by how far through the step we are.
float L(vec2 u){ return dot(textureLod(uTex,u,0.).rgb,vec3(.299,.587,.114)); }
void main(){
  vec2 p=1./uSize; float m=L(vUV), n=L(vUV+vec2(0,p.y)), s=L(vUV-vec2(0,p.y)), e=L(vUV+vec2(p.x,0)), w=L(vUV-vec2(p.x,0)), hi=max(m,max(max(n,s),max(e,w))), lo=min(m,min(min(n,s),min(e,w))), k=hi-lo;
  if(k<max(.035,hi*.09)){ o=vec4(textureLod(uTex,vUV,0.).rgb,1.); return; }
  float ne=L(vUV+p), sw=L(vUV-p), nw=L(vUV+vec2(-p.x,p.y)), se=L(vUV+vec2(p.x,-p.y)); bool flat_=abs(nw+sw-2.*w)+2.*abs(n+s-2.*m)+abs(ne+se-2.*e)>=abs(nw+ne-2.*n)+2.*abs(w+e-2.*m)+abs(sw+se-2.*s);
  float a=flat_?s:w, b=flat_?n:e, ga=abs(a-m), gb=abs(b-m); vec2 across=flat_?vec2(0,p.y):vec2(p.x,0), along=flat_?vec2(p.x,0):vec2(0,p.y); if(ga>gb){ across=-across; b=a; } float mid=(m+b)*.5, g=max(ga,gb)*.25;
  vec2 q=vUV+across*.5, l=q, r=q; float dl=0., dr=0.; bool el=false, er=false; const float st[8]=float[](1.,1.,1.,1.5,2.,2.,4.,8.);
  for(int i=0;i<8;i++){ if(!el){ l-=along*st[i]; dl=L(l)-mid; el=abs(dl)>=g; } if(!er){ r+=along*st[i]; dr=L(r)-mid; er=abs(dr)>=g; } if(el&&er) break; }
  float sl=flat_?vUV.x-l.x:vUV.y-l.y, sr=flat_?r.x-vUV.x:r.y-vUV.y; bool right=(sl<sr?dl:dr)<0.!=(m-mid)<0.; float off=right?.5-min(sl,sr)/(sl+sr):0.;
  float sub=clamp(abs((2.*(n+s+e+w)+ne+nw+se+sw)/12.-m)/k,0.,1.); sub=sub*sub*(3.-2.*sub); off=max(off,sub*sub*.70); o=vec4(textureLod(uTex,vUV+across*off,0.).rgb,1.); }
