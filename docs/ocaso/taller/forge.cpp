// Orthographic colour and irradiance bake. Input is a stream of world-space triangles.
// Uses jittered area shadows and a Fibonacci sphere to integrate short-range visibility.
#include <cstdio>
#include <cstdlib>
#include <vector>
#include <cmath>
#include <algorithm>
using namespace std;
struct Vec {
 float x,y,z;
 Vec operator+(Vec b)const{return {x+b.x,y+b.y,z+b.z};}
 Vec operator-(Vec b)const{return {x-b.x,y-b.y,z-b.z};}
 Vec operator*(float s)const{return {x*s,y*s,z*s};}
 float dot(Vec b)const{return x*b.x+y*b.y+z*b.z;}
 Vec norm()const{return *this*(1.f/sqrtf(max(1.e-12f,dot(*this))));}
 Vec cross(Vec b)const{return {y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x};}
};
struct Vertex { Vec p,n; };
struct Face { Vertex a,b,c; Vec col; float kind; };
struct Pixel {Vec p,n,c; float kind,sun,open,total;};
struct Plane {
 Vec u,v,d; float sx,sy,tx,ty;
 Plane(Vec dir):d(dir.norm()){u=Vec{d.z,0,-d.x}.norm();v=u.cross(d);}
 Vec project(Vec p)const{return {u.dot(p)*sx+tx,v.dot(p)*sy+ty,d.dot(p)};}
};
vector<Face> faces;
vector<Pixel> px;
template<bool screen> void raster(const Plane& plane,int w,int h,vector<float>&z) {
 fill(z.begin(),z.end(),-1.e6f);
 for (auto &f:faces){
 Vec a=plane.project(f.a.p),b=plane.project(f.b.p),c=plane.project(f.c.p);
 float bx=b.x-a.x,by=b.y-a.y,cx=c.x-a.x,cy=c.y-a.y,det=bx*cy-cx*by;
 if (abs(det)<.00001f) continue;
 float id=1/det;
 int l=max(0,(int)ceil(min(a.x,min(b.x,c.x)))),r=min(w-1,(int)floor(max(a.x,max(b.x,c.x)))),
     t=max(0,(int)ceil(min(a.y,min(b.y,c.y)))),bot=min(h-1,(int)floor(max(a.y,max(b.y,c.y))));
 for(int y=t;y<=bot;y++)for(int x=l;x<=r;x++){
 float j=((x-a.x)*cy-(y-a.y)*cx)*id,k=((y-a.y)*bx-(x-a.x)*by)*id,i=1-j-k;
 if(min(i,min(j,k))<-.00001f)continue;
 int idx=x+y*w;float depth=i*a.z+j*b.z+k*c.z;if(depth<=z[idx])continue;
 z[idx]=depth;
 if(screen){
 auto &p=px[idx];
 p.p=f.a.p*i+f.b.p*j+f.c.p*k;
 p.n=(f.a.n*i+f.b.n*j+f.c.n*k).norm();
 if(p.n.dot(plane.d)<0)p.n=p.n*(-1);
 p.c=f.col;p.kind=f.kind;
 }
 }
 }
}
float sat(float v){return min(1.f,max(0.f,v));}
int main(int argc,char **argv){
 if(argc!=9)return 1;
 int w=atoi(argv[1]),h=atoi(argv[2]),ao=atoi(argv[3]),direct=max(5,ao/3);
 float el=atof(argv[4])*.017453293f,pad=atof(argv[5]),bottom=atof(argv[6]),yaw=atof(argv[7])*.017453293f,fit=atof(argv[8]);
 Face f;while(fread(&f,sizeof(Face),1,stdin)==1)faces.push_back(f);
 if(faces.empty())return 2;
 Plane eye({sinf(yaw)*cosf(el),sinf(el),cosf(yaw)*cosf(el)});
 float l=1e5,r=-1e5,t=1e5,b=-1e5;Vec center={};
 for(auto &face:faces)for(auto p:{face.a.p,face.b.p,face.c.p}){
 float x=eye.u.dot(p),y=eye.v.dot(p);
 l=min(l,x);r=max(r,x);t=min(t,y);b=max(b,y);center=center+p;}
 center=center*(1.f/(faces.size()*3));float R=0;
 for(auto &face:faces)for(auto p:{face.a.p,face.b.p,face.c.p})R=max(R,(p-center).dot(p-center));
 R=sqrtf(R);int S=ao>=36?1152:640;
 eye.sx=(w-2)*(1-2*pad)/(r-l);eye.sy=(h-2)*(1-pad-abs(bottom))/(b-t);
 float q=min(eye.sx,eye.sy);eye.sx=q+(eye.sx-q)*fit;eye.sy=q+(eye.sy-q)*fit;
 eye.tx=(w-1-(r+l)*eye.sx)*.5f;
 eye.ty=bottom<0?(h-1-(t+b)*eye.sy)*.5f:(h-1)*(1-bottom)-b*eye.sy;
 int size=w*h;px.resize(size);vector<float> z(size);raster<true>(eye,w,h,z);
 vector<int> visible;for(int i=0;i<size;i++)if(z[i]>-1.e5)visible.push_back(i);
 vector<float> shadow(S*S);
 Vec sun=Vec{-.69,1,.48}.norm();
 for(int pass=-direct;pass<ao;pass++){
 float a=pass*2.399963f,y=(pass+.5f)*2/ao-1,rad=sqrtf(max(0.f,1-y*y)),jitter=.115f*sqrtf(-min(pass,0)/(float)direct);
 Plane sky(pass<0?sun+Vec{jitter*cosf(a),0,jitter*sinf(a)}:Vec{rad*cosf(a),y,rad*sinf(a)});
 sky.sx=sky.sy=(S*.5f-3)/R;sky.tx=S*.5f-sky.u.dot(center)*sky.sx;sky.ty=S*.5f-sky.v.dot(center)*sky.sy;
 raster<false>(sky,S,S,shadow);
 for(int i:visible){
 auto &p=px[i];float f=p.n.dot(sky.d);if(f<=0)continue;
 Vec v=sky.project(p.p);
 int idx=int(v.y+.5f)*S+int(v.x+.5f);if(idx<0||idx>=S*S)continue;
 float delta=shadow[idx]-v.z;
 bool hit=delta>.8f/(sky.sx*(f+.035f));
 if(pass<0){if(!hit)p.sun+=f/direct;}
 else{p.total+=f;p.open+=f*(hit?min(.77f,delta/(R*.9f)):1.f);}
 }}
 vector<unsigned char> rgba(size*4);
 Vec halfv=(sun+eye.d).norm();
 for(int i:visible){
 auto &p=px[i];float vis=p.open/max(.0001f,p.total);
 float nv=sat(p.n.dot(eye.d)),up=p.n.y,amb=(.12f+.88f*vis*vis)*(.79f+.21f*up),light=p.sun*(.74f+.26f*vis);
 float rim=powf(1-nv,3)*vis,gloss=powf(sat(p.n.dot(halfv)),p.kind==1?20:38)*p.sun;
 float bevel=0;
 for(int k:{-w,-1,1,w})if(i+k>=0&&i+k<size&&z[i+k]>-1.e5f) {
 float slope=max(0.f,1-p.n.dot(px[i+k].n));float d=(z[i]-z[i+k])*eye.sx;
 if(d>-.15f&&d<4)bevel+=min(.65f,slope)*.085f;
 }
 float sparkle=(p.kind==1?.8f:.085f)*gloss+bevel*(.36f+light)+rim*.12f;
 float cold[3]={.48f,.64f,.91f},warm[3]={1.17f,.99f,.75f};
 float patina=1+.016f*sinf(54*p.p.x+30*p.p.y+19*p.p.z)*sinf(68*p.p.z-83*p.p.y);
 for(int k=0;k<3;k++){
 float c=k==0?p.c.x:(k==1?p.c.y:p.c.z);
 float val=c*(cold[k]*amb+warm[k]*light)*patina+sparkle*(.6f+.4f*c)+.005f;
 if(p.kind==2)val=c*1.35f+.05f;
 if(val>.78f)val=.78f+.22f*(1-expf(-4.54f*(val-.78f)));
 rgba[4*i+k]=(unsigned char)(255*powf(sat(val),.465f)+.5f);
 }rgba[4*i+3]=255;
 }
 fwrite(rgba.data(),1,rgba.size(),stdout);
}
