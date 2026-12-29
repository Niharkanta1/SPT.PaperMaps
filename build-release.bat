@echo off
setlocal
pushd "%~dp0"
if errorlevel 1 exit /b 1

dotnet msbuild src\Package.proj -nologo -v:minimal %*
set "BUILD_EXIT_CODE=%ERRORLEVEL%"

popd
exit /b %BUILD_EXIT_CODE%
