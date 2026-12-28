"""Run in a disposable Python process against a local x64 OBS installation."""
import ctypes as c
import os
import pathlib
import sys
import time

root = pathlib.Path(__file__).resolve().parents[1]
runtime = pathlib.Path(sys.argv[1]).resolve()
os.chdir(runtime)
dlls = os.add_dll_directory(str(runtime))
obs = c.CDLL(str(runtime / "obs.dll"))
plugin = c.CDLL(str(root / "build/obs-plugin/Release/lensbridge-obs.dll"))
ptr = c.c_void_p
obs.obs_startup.restype = c.c_bool
obs.obs_source_create_private.restype = ptr
obs.obs_source_get_display_name.restype = c.c_char_p
plugin.obs_module_load.restype = c.c_bool
if plugin.obs_module_ver() != obs.obs_get_version():
    raise RuntimeError("OBS version mismatch")
if not obs.obs_startup(b"en-US", None, None):
    raise RuntimeError("libobs startup failed")
try:
    assert plugin.obs_module_load()
    source_id = b"lensbridge_input_v1"
    assert obs.obs_source_get_display_name(source_id) == b"LensBridge Camera"
    sources = []
    try:
        for name in (b"A", b"B"):
            source = ptr(obs.obs_source_create_private(source_id, name, None))
            assert source.value
            sources.append(source)
            obs.obs_source_inc_showing(source)
        time.sleep(.3)
        for source in sources:
            obs.obs_source_dec_showing(source)
    finally:
        for source in sources:
            obs.obs_source_release(source)
    print("PASS module registration, two source instances and visibility lifecycle")
finally:
    obs.obs_shutdown()

