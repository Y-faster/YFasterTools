@echo off
rem Cai YFaster Tools (bam dup). Giai nen het file zip truoc khi chay.
rem Mac dinh cai vao %ProgramFiles%\Autodesk\ApplicationPlugins (tu hoi quyen Admin). AutoCAD 2026 khong nap tu ProgramData.
rem Tham so them: -CurrentUser (chi nguoi dung hien tai, %APPDATA%), -Uninstall, -Check (chi kiem tra)
setlocal
set "HERE=%~dp0"

rem 1) Chay thang tu trong file zip (chua giai nen): Windows chi chep rieng install.cmd ra thu muc Temp
if not exist "%HERE%install.ps1" goto :notExtracted
if /I "%~1"=="-Uninstall" goto :runPs
if /I "%~1"=="-Check" goto :runPs
if not exist "%HERE%YFaster.bundle\PackageContents.xml" goto :notExtracted

:runPs
rem 2) Cach chinh: PowerShell (chep + go chan file + TRUSTEDPATHS + bao cao)
powershell -NoProfile -ExecutionPolicy Bypass -File "%HERE%install.ps1" %*
if not errorlevel 1 goto :done
if /I "%~1"=="-Uninstall" goto :done
if /I "%~1"=="-Check" goto :done
if /I "%~1"=="-CurrentUser" goto :done

rem 3) Du phong khi PowerShell bi chan (chinh sach may cong ty) hoac loi: chep truc tiep
echo.
echo PowerShell khong chay het (xem loi ben tren). Thu cai bang cach chep truc tiep...
tasklist /FI "IMAGENAME eq acad.exe" 2>nul | find /I "acad.exe" >nul
if not errorlevel 1 (
  echo AutoCAD/Civil 3D dang chay. Dong het roi chay lai install.cmd.
  goto :done
)
set "TARGET=%ProgramFiles%\Autodesk\ApplicationPlugins\YFaster.bundle"
set "OLD=%ProgramData%\Autodesk\ApplicationPlugins\YFaster.bundle"
if exist "%TARGET%" rmdir /s /q "%TARGET%"
xcopy "%HERE%YFaster.bundle" "%TARGET%\" /E /I /Y /Q >nul
if errorlevel 1 (
  echo LOI: khong chep duoc vao "%TARGET%".
  echo Chuot phai install.cmd ^> Run as administrator roi chay lai.
  goto :done
)
rem Go dau "tai tu Internet" (thay the Unblock-File)
for /r "%TARGET%" %%F in (*) do type nul > "%%F:Zone.Identifier" 2>nul
if exist "%OLD%" rmdir /s /q "%OLD%"
echo Da chep vao "%TARGET%".
echo Mo AutoCAD/Civil 3D: neu duoc hoi co nap YFaster khong thi chon "Always load".
goto :done

:notExtracted
echo LOI: khong thay thu muc YFaster.bundle canh install.cmd.
echo Hay GIAI NEN toan bo file zip (chuot phai ^> Extract All) roi chay install.cmd trong thu muc vua giai nen.
echo Khong chay install.cmd khi dang mo ben trong file zip.

:done
echo.
pause
