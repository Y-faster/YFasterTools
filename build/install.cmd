@echo off
rem Cai YFaster Tools cho nguoi dung hien tai. Tham so them: -Uninstall, -AllUsers (can Admin)
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0install.ps1" %*
pause
