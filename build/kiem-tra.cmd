@echo off
rem Kiem tra may: ban AutoCAD/Civil 3D da cai, YFaster da cai o dau, da duoc tin cay (TRUSTEDPATHS) chua.
rem Khong thay doi gi. Ket qua ghi vao %LOCALAPPDATA%\YFaster\install.log
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" -Check
echo.
pause
