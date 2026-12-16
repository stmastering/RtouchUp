#include "humanpro_engine.h"
#include <algorithm>
#include <cmath>
#include <cstring>
#include <limits>
#include <vector>
namespace {
int validate(const uint8_t* input,int32_t width,int32_t height,int32_t stride,uint8_t* output,size_t length){
 if(!input||!output||width<=0||height<=0)return 1;
 if(width>std::numeric_limits<int32_t>::max()/4)return 2;
 if(stride<width*4)return 3;
 if(static_cast<size_t>(height)>std::numeric_limits<size_t>::max()/static_cast<size_t>(stride))return 4;
 if(length<static_cast<size_t>(stride)*static_cast<size_t>(height))return 5;
 return 0;
}
int lum(const uint8_t* p){return (77*p[2]+150*p[1]+29*p[0])>>8;}
int med(std::vector<int>& v){auto m=v.begin()+v.size()/2;std::nth_element(v.begin(),m,v.end());return *m;}
}
extern "C" HP_API int HP_CALL hp_process_bgra8(const uint8_t* input,int32_t width,int32_t height,int32_t stride,uint8_t* output,size_t length){
 int s=validate(input,width,height,stride,output,length);if(s)return s;
 std::memmove(output,input,static_cast<size_t>(stride)*height);return 0;
}
extern "C" HP_API int HP_CALL hp_retouch_bgra8(const uint8_t* input,int32_t width,int32_t height,int32_t stride,
 const uint8_t* mask,size_t mask_length,float cleanup,float smoothing,uint8_t* output,size_t length){
 int s=validate(input,width,height,stride,output,length);if(s)return s;
 if(!std::isfinite(cleanup)||cleanup<0||cleanup>1||!std::isfinite(smoothing)||smoothing<0||smoothing>1)return 7;
 if((cleanup>0||smoothing>0)&&!mask)return 6;
 if(mask){if(static_cast<size_t>(height)>std::numeric_limits<size_t>::max()/static_cast<size_t>(width))return 4;
 if(mask_length<static_cast<size_t>(width)*height)return 8;}
 size_t bytes=static_cast<size_t>(stride)*height;std::memmove(output,input,bytes);
 if(cleanup==0&&smoothing==0)return 0;
 const std::vector<uint8_t> src(input,input+bytes);
 constexpr float spatial[5]={0.13533528f,0.60653066f,1.0f,0.60653066f,0.13533528f};
 std::vector<int> lumas;lumas.reserve(24);
 std::vector<int> channels[3];for(auto& c:channels)c.reserve(24);
 for(int y=0;y<height;++y)for(int x=0;x<width;++x){
  size_t mi=static_cast<size_t>(y)*width+x;float coverage=mask[mi]/255.0f;if(coverage<=0)continue;
  size_t center=static_cast<size_t>(y)*stride+x*4;
  if(cleanup>0&&x>=2&&y>=2&&x+2<width&&y+2<height){
   lumas.clear();for(auto& c:channels)c.clear();
   for(int dy=-2;dy<=2;++dy)for(int dx=-2;dx<=2;++dx){if(!dx&&!dy)continue;
    size_t p=static_cast<size_t>(y+dy)*stride+(x+dx)*4;lumas.push_back(lum(&src[p]));
    for(int c=0;c<3;++c)channels[c].push_back(src[p+c]);}
   int local=med(lumas);std::vector<int> dev;dev.reserve(24);
   for(int v:lumas)dev.push_back(std::abs(v-local));int mad=med(dev),coherent=0;
   for(int v:lumas)if(std::abs(v-local)<=std::max(10,2*mad+5))++coherent;
   int delta=std::abs(lum(&src[center])-local);
   if(coherent>=12&&delta>std::max(14,3*mad+9))for(int c=0;c<3;++c){
    int target=med(channels[c]);float a=cleanup*coverage;
    output[center+c]=static_cast<uint8_t>(std::clamp(std::lround(src[center+c]*(1-a)+target*a),0l,255l));}
  }
  if(smoothing>0){double sums[3]={0,0,0},total=0;
   for(int dy=-2;dy<=2;++dy){int sy=y+dy;if(sy<0||sy>=height)continue;
    for(int dx=-2;dx<=2;++dx){int sx=x+dx;if(sx<0||sx>=width)continue;
     size_t p=static_cast<size_t>(sy)*stride+sx*4;double db=src[p]-src[center],dg=src[p+1]-src[center+1],dr=src[p+2]-src[center+2];
     double range=std::exp(-(db*db+dg*dg+dr*dr)/(2.0*28.0*28.0));
     double w=spatial[dx+2]*spatial[dy+2]*range;total+=w;for(int c=0;c<3;++c)sums[c]+=src[p+c]*w;}}
   if(total>0)for(int c=0;c<3;++c){double filtered=sums[c]/total;float a=smoothing*coverage;
    output[center+c]=static_cast<uint8_t>(std::clamp(std::lround(output[center+c]*(1-a)+filtered*a),0l,255l));}
  }
 }
 return 0;
}
