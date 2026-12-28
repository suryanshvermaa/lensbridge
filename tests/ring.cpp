#include "ring.hpp"
#include <thread>
#include <atomic>
#include <cassert>
#define CHECK(x) if(!(x)) return __LINE__
int main(){
    auto key=L"Local\\LensBridge.test."+std::to_wstring(GetCurrentProcessId());
    lb::Channel writer;
    CHECK(writer.connect(key,true));
    lb::Frame frame;
    CHECK(!writer.read(frame));
    std::vector<unsigned char> bytes(1280*720*4);
    CHECK(!writer.write(bytes.data(),640,480,1));
    CHECK(!writer.write(bytes.data(),~0u,1,4));
    std::atomic_int passed{};
    auto read=[&](){
        lb::Channel reader;
        lb::Frame f;
        if(!reader.connect(key,false)) return;
        for(int i=0;i<100;i++) {
            if(reader.read(f)){
                for(auto b:f.pixels) if(b!=f.pixels.front()) return;
            }
            Sleep(1);
        }
        if(f.meta.sequence) ++passed;
    };
    std::jthread one(read),two(read);
    for(int i=0;i<80;i++){
        unsigned w=i%2?1280:640;
        memset(bytes.data(),i,bytes.size());
        CHECK(writer.write(bytes.data(),w,720,w*720*4));
        Sleep(1);
    }
    one.join(); two.join();
    CHECK(passed==2 && writer.read(frame) && frame.pixels.back()==79);
    CHECK(!frame.meta.valid(frame.meta.tick+1000));
    frame.meta.abi++;
    CHECK(!frame.meta.valid(frame.meta.tick));
}
