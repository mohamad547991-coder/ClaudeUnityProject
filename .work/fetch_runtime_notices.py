from pathlib import Path
import urllib.request
pairs=[('GCC-GPL-3.0.txt','https://raw.githubusercontent.com/gcc-mirror/gcc/master/COPYING3'),('GCC-Runtime-Library-Exception-3.1.txt','https://raw.githubusercontent.com/gcc-mirror/gcc/master/COPYING.RUNTIME'),('MinGW-winpthreads-COPYING.txt','https://raw.githubusercontent.com/mingw-w64/mingw-w64/master/mingw-w64-libraries/winpthreads/COPYING')]
for name,url in pairs:
 try:
  data=urllib.request.urlopen(url,timeout=12).read();(Path('ThirdParty')/name).write_bytes(data);print(name,len(data),flush=True)
 except Exception as exc:print(type(exc).__name__,str(exc),flush=True)
