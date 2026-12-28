#include "ring.hpp"
#include <mfapi.h>
#include <mfidl.h>
#include <wrl.h>
#include <cstdio>
using Microsoft::WRL::ComPtr;
#define CHECK(x) do{HRESULT hr_=(x); if(FAILED(hr_)){printf("%s: %08lx\n",#x,hr_);return 1;}}while(0)
int exercise(unsigned type){
    auto mod=LoadLibraryW(L"LensCamera.dll");
    if(!mod) return 2;
    auto factory=(decltype(&DllGetClassObject))GetProcAddress(mod,"DllGetClassObject");
    if(!factory) return 3;
    CLSID cls{};
    CHECK(CLSIDFromString(L"{F33D73FB-B88E-42B4-A968-636342795F80}",&cls));
    ComPtr<IClassFactory> f;
    CHECK(factory(cls,IID_PPV_ARGS(&f)));
    ComPtr<IMFActivate> a;
    CHECK(f->CreateInstance(nullptr,IID_PPV_ARGS(&a)));
    ComPtr<IMFMediaSource> s;
    CHECK(a->ActivateObject(IID_PPV_ARGS(&s)));
    ComPtr<IMFSampleAllocatorControl> control;
    CHECK(s.As(&control));
    ComPtr<IMFVideoSampleAllocatorEx> allocator;
    CHECK(MFCreateVideoSampleAllocatorEx(IID_PPV_ARGS(&allocator)));
    CHECK(control->SetDefaultAllocator(0,allocator.Get()));
    ComPtr<IMFPresentationDescriptor> pd;
    CHECK(s->CreatePresentationDescriptor(&pd));
    CHECK(pd->SelectStream(0));
    BOOL selected;
    ComPtr<IMFStreamDescriptor> sd;
    CHECK(pd->GetStreamDescriptorByIndex(0,&selected,&sd));
    ComPtr<IMFMediaTypeHandler> handler;
    CHECK(sd->GetMediaTypeHandler(&handler));
    ComPtr<IMFMediaType> mt;
    CHECK(handler->GetMediaTypeByIndex(type,&mt));
    CHECK(handler->SetCurrentMediaType(mt.Get()));
    PROPVARIANT empty{};
    CHECK(s->Start(pd.Get(),nullptr,&empty));
    ComPtr<IMFMediaEvent> event;
    CHECK(s->GetEvent(0,&event));
    PROPVARIANT v{};
    CHECK(event->GetValue(&v));
    if(v.vt!=VT_UNKNOWN) return 4;
    ComPtr<IMFMediaStream> stream;
    CHECK(v.punkVal->QueryInterface(IID_PPV_ARGS(&stream)));
    PropVariantClear(&v);
    CHECK(stream->GetEvent(0,&event));
    lb::Publisher pub;
    LONGLONG previous=0;
    for(unsigned color:{0xff000000u,0xffffffffu}){
        std::vector<unsigned> pixels(640*360,color);
        if(!pub.send(pixels.data(),640,360,640*360*4)) return 5;
        CHECK(stream->RequestSample(nullptr));
        CHECK(stream->GetEvent(0,&event));
        CHECK(event->GetValue(&v));
        if(v.vt!=VT_UNKNOWN) return 6;
        ComPtr<IMFSample> sample;
        CHECK(v.punkVal->QueryInterface(IID_PPV_ARGS(&sample)));
        PropVariantClear(&v);
        LONGLONG time,duration;
        CHECK(sample->GetSampleTime(&time));
        CHECK(sample->GetSampleDuration(&duration));
        if(time<=previous || duration!=333333) return 7;
        previous=time;
        ComPtr<IMFMediaBuffer> buf;
        CHECK(sample->GetBufferByIndex(0,&buf));
        BYTE* data;
        CHECK(buf->Lock(&data,nullptr,nullptr));
        int first=data[0];
        CHECK(buf->Unlock());
        printf("type %u pixel %d\n",type,first);
        if(abs(first-int(color&255))>24) return 8;
    }
    CHECK(s->Stop());
    CHECK(s->Shutdown());
    return 0;
}
int main(){
    CHECK(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
    CHECK(MFStartup(MF_VERSION));
    auto rc=exercise(0);
    if(!rc) rc=exercise(1);
    MFShutdown();
    CoUninitialize();
    return rc;
}
