Unicode true
!ifdef TEST_ROOT
  !ifndef TEST_ID
    !error "TEST_ID is required for an isolated installer."
  !endif
  RequestExecutionLevel user
  !define INSTALL_ID "${TEST_ID}"
  !define APP_DIR "${TEST_ROOT}\installed"
  !define PROFILE_DIR "${TEST_ROOT}\profile"
  !define MENU_DIR "${TEST_ROOT}\StartMenu"
  !define DESKTOP_LINK "${TEST_ROOT}\QSL 邮务台.lnk"
!else
  RequestExecutionLevel admin
  !define INSTALL_ID "QslPost"
  !define APP_DIR "$LOCALAPPDATA\Programs\QslPost"
  !define PROFILE_DIR "$LOCALAPPDATA\QslPost"
  !define MENU_DIR "$SMPROGRAMS\QSL 邮务台"
  !define DESKTOP_LINK "$DESKTOP\QSL 邮务台.lnk"
!endif
!define INSTALL_KEY "Software\${INSTALL_ID}"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\${INSTALL_ID}"
ManifestDPIAware true
CRCCheck force
SetCompressor /SOLID lzma
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "WinVer.nsh"
!include "x64.nsh"
!define RELEASE_VERSION "2.0.0"
Name "QSL 邮务台"
Caption "QSL 邮务台 ${RELEASE_VERSION} 安装向导"
OutFile "${OUTPUT}"
!ifdef SIGNED_BUILD
  !uninstfinalize 'powershell.exe -NoLogo -NoProfile -NonInteractive -File "$%QSL_SIGN_SCRIPT%" -Path "%1"' = 0
!endif
InstallDir "${APP_DIR}"
InstallDirRegKey HKCU "${INSTALL_KEY}" "InstallDir"
Icon "${ICON}"
UninstallIcon "${ICON}"
VIProductVersion "${RELEASE_VERSION}.0"
VIAddVersionKey /LANG=2052 "ProductName" "QSL 邮务台"
VIAddVersionKey /LANG=2052 "FileDescription" "QSL 卡片收发与封发系统安装程序"
VIAddVersionKey /LANG=2052 "FileVersion" "${RELEASE_VERSION}"
VIAddVersionKey /LANG=2052 "ProductVersion" "${RELEASE_VERSION}"
VIAddVersionKey /LANG=2052 "LegalCopyright" "QSL Post contributors"
!define MUI_ICON "${ICON}"
!define MUI_UNICON "${ICON}"
!define MUI_WELCOMEFINISHPAGE_BITMAP "${__FILEDIR__}\wizard-panel.bmp"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "安装 QSL 邮务台 ${RELEASE_VERSION}"
!define MUI_WELCOMEPAGE_TEXT "管理业余无线电 QSL 卡片的登记、封发和追溯。$\r$\n$\r$\n升级前请关闭 QSL 邮务台，并使用原安装时的 Windows 账户运行安装包。$\r$\n$\r$\n升级将保留台账、打印设置及备份。"
!insertmacro MUI_PAGE_WELCOME
!define MUI_DIRECTORYPAGE_TEXT_TOP "请选择程序安装目录。升级时会带入原路径。$\r$\n台账和备份保存在独立的资料目录。"
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CheckDirectory
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "QSL 邮务台已安装"
!define MUI_FINISHPAGE_TEXT "已添加桌面和开始菜单快捷方式。$\r$\n$\r$\n启动后，按 F1 可查阅使用手册。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\QslPost.exe"
!define MUI_FINISHPAGE_RUN_TEXT "打开 QSL 邮务台"
!ifdef TEST_ROOT
  !define MUI_FINISHPAGE_RUN_PARAMETERS '--data $\"${PROFILE_DIR}\Data$\"'
!else
  !define MUI_FINISHPAGE_RUN_FUNCTION LaunchFromDesktop
!endif
!insertmacro MUI_PAGE_FINISH
!include "nsDialogs.nsh"
Var DeleteCheck
Var ClearData
UninstPage custom un.Options un.ConfirmOptions
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "SimpChinese"

!ifndef TEST_ROOT
Function LaunchFromDesktop
  ; Let the desktop shell launch the app under the interactive user's token.
  ClearErrors
  Exec '"$WINDIR\explorer.exe" "$INSTDIR\QslPost.exe"'
  IfErrors 0 +2
  MessageBox MB_OK|MB_ICONINFORMATION "请从桌面快捷方式打开 QSL 邮务台。"
FunctionEnd
!endif

Function un.Options
  StrCpy $ClearData 0
  !insertmacro MUI_HEADER_TEXT "卸载 QSL 邮务台" "请选择是否同时清除本机资料。"
  nsDialogs::Create 1018
  Pop $0
  StrCmp $0 error 0 +2
  Abort
  ${NSD_CreateLabel} 0 4u 100% 30u "默认保留台账、自动备份、台站设置、打印偏好和查询缓存。请先关闭 QSL 邮务台。"
  Pop $0
  ${NSD_CreateCheckbox} 0 43u 100% 18u "同时清除本机台账、备份和缓存"
  Pop $DeleteCheck
  ${NSD_Uncheck} $DeleteCheck
  nsDialogs::Show
FunctionEnd

Function un.ConfirmOptions
  StrCpy $ClearData 0
  ${NSD_GetState} $DeleteCheck $0
  StrCmp $0 ${BST_CHECKED} 0 done
  MessageBox MB_YESNO|MB_ICONEXCLAMATION|MB_DEFBUTTON2 "确认永久删除本机台账、自动备份、台站设置、打印偏好、演示资料和查询缓存？此操作无法撤销。" /SD IDNO IDYES confirmed
  Abort
  confirmed:
  StrCpy $ClearData 1
  done:
FunctionEnd

Function .onInit
  SetShellVarContext current
  SetRegView 32
  ${IfNot} ${AtLeastWinXP}
    MessageBox MB_OK|MB_ICONSTOP "本安装程序需要 Windows XP SP3 或更新版本。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  ${If} ${IsWinXP}
  ${AndIfNot} ${AtLeastServicePack} 3
    MessageBox MB_OK|MB_ICONSTOP "请先安装 Windows XP Service Pack 3，再运行安装程序。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  ReadRegDWORD $0 HKLM "Software\Microsoft\NET Framework Setup\NDP\v4\Full" "Install"
  ${If} $0 != 1
  ${AndIf} ${RunningX64}
    SetRegView 64
    ReadRegDWORD $0 HKLM "Software\Microsoft\NET Framework Setup\NDP\v4\Full" "Install"
    SetRegView 32
  ${EndIf}
  ${If} $0 != 1
    MessageBox MB_OK|MB_ICONINFORMATION "未检测到 .NET Framework 4.0 Full 或较新的 4.x 运行库。请先安装 Microsoft .NET Framework，再运行本安装程序。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
FunctionEnd


; Exclusive OPEN_EXISTING checks write and delete access without truncation.
!macro ProbeFile relative
  StrCpy $4 "$INSTDIR\${relative}"
  System::Call 'kernel32::CreateFileW(w r4, i 0x40010000, i 0, p 0, i 3, i 0, p 0) p.r0 ?e'
  Pop $1
  ${If} $0 == -1
    ${If} $1 != 2
    ${AndIf} $1 != 3
      Goto failed
    ${EndIf}
  ${Else}
    System::Call 'kernel32::CloseHandle(p r0)'
  ${EndIf}
!macroend

!macro ProbeDirectory folder
  ClearErrors
  GetTempFileName $2 "${folder}"
  IfErrors denied
  Rename "$2" "$2.qsl-test"
  ${If} ${Errors}
    Delete "$2"
    Goto denied
  ${EndIf}
  Delete "$2.qsl-test"
  IfErrors denied
!macroend

!macro Preflight prefix
Function ${prefix}Preflight
  retry:
  !if "${prefix}" == ""
    ClearErrors
    CreateDirectory "$INSTDIR"
    IfErrors denied
    CreateDirectory "$INSTDIR\tracking"
    IfErrors denied
  !endif
  !insertmacro ProbeDirectory "$INSTDIR"
  IfFileExists "$INSTDIR\tracking\*.*" 0 skipTracking
  !insertmacro ProbeDirectory "$INSTDIR\tracking"
  skipTracking:
  !insertmacro ProbeFile "QslPost.exe"
  !insertmacro ProbeFile "QslPost.exe.config"
  !insertmacro ProbeFile "使用说明.txt"
  !insertmacro ProbeFile "tracking\QslPost.TrackingView.dll"
  !insertmacro ProbeFile "tracking\Microsoft.Web.WebView2.Core.dll"
  !insertmacro ProbeFile "tracking\Microsoft.Web.WebView2.WinForms.dll"
  !insertmacro ProbeFile "tracking\WebView2Loader.dll"
  !insertmacro ProbeFile "tracking\LICENSE.txt"
  !insertmacro ProbeFile "tracking\NOTICE.txt"
  !if "${prefix}" == ""
    !insertmacro ProbeFile "Uninstall.exe"
  !endif
  StrCpy $5 0
  Return
  failed:
  StrCmp $1 32 busy
  StrCmp $1 33 busy
  StrCmp $1 1224 busy
  denied:
  StrCpy $5 5
  !if "${prefix}" == ""
    MessageBox MB_OK|MB_ICONEXCLAMATION "当前目录或文件无法写入。请检查只读属性和写入权限。$\r$\n$INSTDIR$\r$\n$\r$\n安装程序已请求管理员权限。若仍无法写入，请检查文件保护设置或选择其他安装目录。" /SD IDOK
  !else
    MessageBox MB_OK|MB_ICONEXCLAMATION "无法修改安装目录。请检查只读属性及目录权限，再重新卸载。$\r$\n$INSTDIR" /SD IDOK
  !endif
  Return
  busy:
  StrCpy $5 32
  MessageBox MB_RETRYCANCEL|MB_ICONEXCLAMATION "检测到 QSL 邮务台正在运行或文件被占用，请先关闭所有 QSL 邮务台窗口后重试。$\r$\n$\r$\n$4" /SD IDCANCEL IDRETRY retry
FunctionEnd

Function ${prefix}CheckInstall
  Call ${prefix}Preflight
  StrCmp $5 0 +3
  SetErrorLevel $5
  Abort
FunctionEnd
!macroend
!insertmacro Preflight ""
!insertmacro Preflight "un."

Function CheckDirectory
  Call Preflight
  StrCmp $5 0 +2
  Abort
FunctionEnd

; A lock acquired after preflight must not offer Ignore.
!macro CopyChecked source target
  StrCpy $2 "$PLUGINSDIR\${source}"
  StrCpy $4 "$INSTDIR\${target}"
  ${Do}
    System::Call 'kernel32::CopyFileW(w r2, w r4, i 0) i.r0 ?e'
    Pop $1
    ${If} $0 != 0
      ${ExitDo}
    ${EndIf}
    MessageBox MB_RETRYCANCEL|MB_ICONSTOP "无法写入文件。请关闭所有 QSL 邮务台窗口，检查目录权限及磁盘空间后重试。$\r$\n$4$\r$\n系统错误代码 $1" /SD IDCANCEL IDRETRY +3
    SetErrorLevel $1
    Abort
  ${Loop}
!macroend

Section "QSL 邮务台"
  SetShellVarContext current
  SetRegView 32
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  SetOverwrite try
  File "${PAYLOAD}\QslPost.exe"
  File "${PAYLOAD}\QslPost.exe.config"
  File "${PAYLOAD}\使用说明.txt"
  File "${PAYLOAD}\tracking\QslPost.TrackingView.dll"
  File "${PAYLOAD}\tracking\Microsoft.Web.WebView2.Core.dll"
  File "${PAYLOAD}\tracking\Microsoft.Web.WebView2.WinForms.dll"
  File "${PAYLOAD}\tracking\WebView2Loader.dll"
  File "${PAYLOAD}\tracking\LICENSE.txt"
  File "${PAYLOAD}\tracking\NOTICE.txt"
  WriteUninstaller "$PLUGINSDIR\Uninstall.exe"
  Call CheckInstall
  !insertmacro CopyChecked "QslPost.exe" "QslPost.exe"
  !insertmacro CopyChecked "QslPost.exe.config" "QslPost.exe.config"
  !insertmacro CopyChecked "使用说明.txt" "使用说明.txt"
  !insertmacro CopyChecked "QslPost.TrackingView.dll" "tracking\QslPost.TrackingView.dll"
  !insertmacro CopyChecked "Microsoft.Web.WebView2.Core.dll" "tracking\Microsoft.Web.WebView2.Core.dll"
  !insertmacro CopyChecked "Microsoft.Web.WebView2.WinForms.dll" "tracking\Microsoft.Web.WebView2.WinForms.dll"
  !insertmacro CopyChecked "WebView2Loader.dll" "tracking\WebView2Loader.dll"
  !insertmacro CopyChecked "LICENSE.txt" "tracking\LICENSE.txt"
  !insertmacro CopyChecked "NOTICE.txt" "tracking\NOTICE.txt"
  !insertmacro CopyChecked "Uninstall.exe" "Uninstall.exe"
  Delete "$INSTDIR\DemoStation.xml"
  SetOutPath "$INSTDIR"
  CreateDirectory "${MENU_DIR}"
  CreateShortcut "${MENU_DIR}\QSL 邮务台.lnk" "$INSTDIR\QslPost.exe"
  Delete "${MENU_DIR}\独立演示库.lnk"
  Delete "${MENU_DIR}\使用说明.lnk"
  CreateShortcut "${MENU_DIR}\使用手册.lnk" "$INSTDIR\QslPost.exe" "--manual"
  CreateShortcut "${MENU_DIR}\卸载 QSL 邮务台.lnk" "$INSTDIR\Uninstall.exe"
  CreateShortcut "${DESKTOP_LINK}" "$INSTDIR\QslPost.exe"
  WriteRegStr HKCU "${INSTALL_KEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "QSL 邮务台"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${RELEASE_VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\QslPost.exe"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '$\"$INSTDIR\Uninstall.exe$\"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '$\"$INSTDIR\Uninstall.exe$\" /S'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
SectionEnd

Section "Uninstall"
  SetShellVarContext current
  SetRegView 32
  Call un.CheckInstall
  IfSilent keepData
  StrCmp $ClearData 1 0 keepData
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "${PAYLOAD}\QslPost.DataCleanup.exe"
  DetailPrint "正在清除本机台账、设置和查询缓存。"
  ClearErrors
  ExecWait '"$PLUGINSDIR\QslPost.DataCleanup.exe" "${PROFILE_DIR}"' $0
  ${If} ${Errors}
  ${OrIf} $0 != 0
    MessageBox MB_OK|MB_ICONSTOP "清除资料未完成。请关闭 QSL 邮务台及查询窗口，确认资料盘已连接、资料目录可以访问后，再次卸载。" /SD IDOK
    SetErrorLevel 3
    Abort
  ${EndIf}
  keepData:
  SetOutPath "$TEMP"
  Delete "$INSTDIR\QslPost.exe"
  Delete "$INSTDIR\QslPost.exe.config"
  Delete "$INSTDIR\使用说明.txt"
  Delete "$INSTDIR\DemoStation.xml"
  Delete "$INSTDIR\tracking\QslPost.TrackingView.dll"
  Delete "$INSTDIR\tracking\Microsoft.Web.WebView2.Core.dll"
  Delete "$INSTDIR\tracking\Microsoft.Web.WebView2.WinForms.dll"
  Delete "$INSTDIR\tracking\WebView2Loader.dll"
  Delete "$INSTDIR\tracking\LICENSE.txt"
  Delete "$INSTDIR\tracking\NOTICE.txt"
  RMDir "$INSTDIR\tracking"
  Delete "$INSTDIR\Uninstall.exe"
  Delete "${MENU_DIR}\QSL 邮务台.lnk"
  Delete "${MENU_DIR}\独立演示库.lnk"
  Delete "${MENU_DIR}\使用说明.lnk"
  Delete "${MENU_DIR}\使用手册.lnk"
  Delete "${MENU_DIR}\卸载 QSL 邮务台.lnk"
  RMDir "${MENU_DIR}"
  Delete "${DESKTOP_LINK}"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
  DeleteRegKey HKCU "${INSTALL_KEY}"
  RMDir "$INSTDIR"
SectionEnd
