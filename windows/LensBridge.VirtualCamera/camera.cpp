#include <windows.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mfvirtualcamera.h>
#include <wrl.h>
#include <cstdio>
using Microsoft::WRL::ComPtr;
#define HR(x) do{HRESULT result=(x);if(FAILED(result)){printf("%s failed 0x%08lx\n",#x,result);return 1;}}while(0)
int run(const wchar_t* action){
    if(!wcscmp(action,L"list")){
        ComPtr<IMFAttributes> attr;
        HR(MFCreateAttributes(&attr,1));
        HR(attr->SetGUID(MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE,MF_DEVSOURCE_ATTRIBUTE_SOURCE_TYPE_VIDCAP_GUID));
        IMFActivate** devices=nullptr;
        UINT32 count=0;
        HR(MFEnumDeviceSources(attr.Get(),&devices,&count));
        bool found=false;
        for(unsigned i=0;i<count;i++){
            wchar_t name[512]{};
            if(SUCCEEDED(devices[i]->GetString(MF_DEVSOURCE_ATTRIBUTE_FRIENDLY_NAME,name,512,nullptr))
                && wcsstr(name,L"LensBridge Camera")) {wprintf(L"%s\n",name);found=true;}
            devices[i]->Release();
        }
        CoTaskMemFree(devices);
        return found?0:2;
    }
    ComPtr<IMFVirtualCamera> camera;
    HR(MFCreateVirtualCamera(MFVirtualCameraType_SoftwareCameraSource,
        MFVirtualCameraLifetime_System,MFVirtualCameraAccess_CurrentUser,
        L"LensBridge Camera",L"{F33D73FB-B88E-42B4-A968-636342795F80}",nullptr,0,&camera));
    if(!wcscmp(action,L"install")) HR(camera->Start(nullptr));
    else if(!wcscmp(action,L"remove")) HR(camera->Remove());
    else if(!wcscmp(action,L"stop")) HR(camera->Stop());
    else return 3;
    HR(camera->Shutdown());
    return 0;
}
int wmain(int argc,wchar_t** argv){
    if(argc!=2) return 3;
    HR(CoInitializeEx(nullptr,COINIT_MULTITHREADED));
    HR(MFStartup(MF_VERSION));
    int resultCode=run(argv[1]);
    MFShutdown();
    CoUninitialize();
    return resultCode;
}
