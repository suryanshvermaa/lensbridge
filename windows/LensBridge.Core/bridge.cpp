#include "ring.hpp"
extern "C" __declspec(dllexport) int publish(const void* p,unsigned w,unsigned h,unsigned bytes) noexcept {
    try {
        static lb::Publisher output;
        return output.send(p,w,h,bytes);
    } catch(...) {return 0;}
}

#include "audio.hpp"
extern "C" __declspec(dllexport) int audio(const void* data,unsigned size) noexcept {
    static lb::Audio stream;
    lb::Block block{};
    if(!data || size!=sizeof(block.samples)) return 0;
    memcpy(block.samples,data,size);
    return stream.transfer(block,true);
}
