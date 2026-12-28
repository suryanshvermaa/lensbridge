#include "ring.hpp"
extern "C" __declspec(dllexport) int publish(const void* p,unsigned w,unsigned h,unsigned bytes) noexcept {
    try {
        static lb::Publisher output;
        return output.send(p,w,h,bytes);
    } catch(...) {return 0;}
}
