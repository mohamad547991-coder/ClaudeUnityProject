from pathlib import Path
import urllib.request
files={
'GCC-GPL-3.0.txt':'https://www.gnu.org/licenses/gpl-3.0.txt',
'GCC-Runtime-Library-Exception-3.1.txt':'https://www.gnu.org/licenses/gcc-exception-3.1.txt',
'MinGW-winpthreads-COPYING.txt':'https://raw.githubusercontent.com/mingw-w64/mingw-w64/master/mingw-w64-libraries/winpthreads/COPYING'
}
for name,url in files.items():
 try:
  urllib.request.urlretrieve(url,Path('ThirdParty')/name)
  print(name,'saved')
 except Exception as exc: print(name,str(exc))
