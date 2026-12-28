#include "ring.hpp"
#include <chrono>
#include <thread>
#include <cstdio>
int main(int argc,char** argv){
    using namespace std::chrono;
    int count=argc>1?atoi(argv[1]):900;
    constexpr int w=1280,h=720;
    unsigned bars[]={0xffffffff,0xffffff00,0xff00ffff,0xff00ff00,0xffff00ff,0xffff0000,0xff0000ff,0xff101010};
    std::vector<unsigned> pixels(w*h);
    lb::Publisher stream;
    auto start=steady_clock::now();
    int dropped=0;
    for(int frame=0;frame<count;frame++){
        for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            pixels[y*w+x]=abs(x-(frame*7)%w)<6?0xff202020:bars[8*x/w];
        if(!stream.send(pixels.data(),w,h,w*h*4)) dropped++;
        std::this_thread::sleep_until(start+microseconds((frame+1LL)*1000000/30));
    }
    printf("{\"frames\":%d,\"dropped\":%d}\n",count,dropped);
    return dropped!=0;
}
