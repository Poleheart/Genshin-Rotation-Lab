; -*- coding: utf-8 -*-
Unicode true
RequestExecutionLevel user
ManifestDPIAware true
ManifestSupportedOS all
SetCompressor /SOLID lzma
SetCompressorDictSize 32
CRCCheck force
ShowInstDetails nevershow
ShowUninstDetails nevershow
!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "WinVer.nsh"
!define REGKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Poleheart.GenshinRotationLab"
!define LINK "原神排轴 · Genshin Rotation Lab.lnk"
Name "原神排轴"
Caption "原神排轴  ${APPVERSION}  安装向导"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\GenshinRotationLab"
BrandingText "Genshin Rotation Lab   /   ${APPVERSION}   ·   Windows x64"
VIProductVersion "${APPVERSION}.0"
VIAddVersionKey /LANG=2052 "FileDescription" "原神排轴安装程序"
VIAddVersionKey /LANG=2052 "ProductName" "原神排轴"
VIAddVersionKey /LANG=2052 "ProductVersion" "${APPVERSION}"
VIAddVersionKey /LANG=2052 "FileVersion" "${APPVERSION}.0"
VIAddVersionKey /LANG=2052 "LegalCopyright" "© 2026 Genshin Rotation Lab contributors"
!define MUI_ICON "${ROOT}\genshin排轴.ico"
!define MUI_UNICON "${ROOT}\genshin排轴.ico"
!define MUI_ABORTWARNING
!define MUI_WELCOMEPAGE_TITLE "欢迎使用原神排轴"
!define MUI_WELCOMEPAGE_TEXT "在工作台里编排技能、查看逐帧伤害，或在二维战场上练习走位。$\r$\n$\r$\n只为当前用户安装。内含运行库，可离线模拟。升级前请关闭正在运行的工作台。$\r$\n$\r$\n本工具由粉丝制作，与米哈游及其关联公司无隶属或合作关系。模拟结果仅供参考。"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "原神排轴已安装"
!define MUI_FINISHPAGE_TEXT "从开始菜单打开工作台，在「帮助 → 交互教程」开始第一次排轴。按 F1 可查看鼠标所在位置的说明。"
!define MUI_FINISHPAGE_RUN "$INSTDIR\原神排轴.exe"
!define MUI_FINISHPAGE_RUN_TEXT "打开原神排轴"
!define MUI_FINISHPAGE_RUN_NOTCHECKED
!define MUI_FINISHPAGE_SHOWREADME ""
!define MUI_FINISHPAGE_SHOWREADME_TEXT "创建桌面快捷方式"
!define MUI_FINISHPAGE_SHOWREADME_NOTCHECKED
!define MUI_FINISHPAGE_SHOWREADME_FUNCTION CreateDesktopLink
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "将移除本次安装的程序和快捷方式。排轴、练度库、蓝图和首选项会保留在当前用户的本机资料目录。请先关闭工作台。"
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "SimpChinese"

Function .onInit
  ${IfNot} ${RunningX64}
  ${OrIfNot} ${AtLeastWin10}
    MessageBox MB_OK|MB_ICONSTOP "请在 Windows 10 或更新的 64 位系统上运行。" /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  SetShellVarContext current
  SetRegView 64
  ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
  StrCmp $0 "" +2
  StrCpy $INSTDIR "$0"
FunctionEnd

Function CreateDesktopLink
  SetOutPath "$INSTDIR"
  CreateShortcut "$DESKTOP\${LINK}" "$INSTDIR\原神排轴.exe"
  WriteRegDWORD HKCU "${REGKEY}" "DesktopLink" 1
FunctionEnd

; Do not mix a portable copy, an unrelated directory or a second install.
Function ValidateDirectory
  ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
  StrCmp $0 "" fresh
  StrCmp "$0" "$INSTDIR" 0 occupied
  IfFileExists "$INSTDIR\portable.flag" occupied
  IfFileExists "$INSTDIR\.grl-installed" valid
fresh:
  FindFirst $1 $2 "$INSTDIR\*"
loop:
  StrCmp $2 "" close
  StrCmp $2 "." next
  StrCmp $2 ".." next
  FindClose $1
  Goto occupied
next:
  FindNext $1 $2
  Goto loop
close:
  FindClose $1
  Goto valid
occupied:
  MessageBox MB_OK|MB_ICONSTOP "请选择空文件夹。升级时请使用原安装目录，如需更换目录请先卸载旧版。" /SD IDOK
  SetErrorLevel 3
  Abort
valid:
FunctionEnd

; Check for a running process before changing any files, including on upgrades.
!macro RequireClosed file
  ${If} ${FileExists} "$INSTDIR\${file}"
    System::Call 'kernel32::CreateFileW(w "$INSTDIR\${file}", i 0x40000000, i 0, p 0, i 3, i 128, p 0) p.r9'
    ${If} $9 == -1
      MessageBox MB_OK|MB_ICONSTOP "文件正在使用或不可写，请关闭工作台和相关连接后再试。" /SD IDOK
      SetErrorLevel 5
      Abort
    ${EndIf}
    System::Call 'kernel32::CloseHandle(p r9)'
  ${EndIf}
!macroend

!macro RequireIdle
  !insertmacro RequireClosed "原神排轴.exe"
  !insertmacro RequireClosed "原神排轴.dll"
  !insertmacro RequireClosed "engine\gcsim.exe"
  !insertmacro RequireClosed "engine\js\node.exe"
  !insertmacro RequireClosed "sync\runtime\python.exe"
!macroend

Section "原神排轴"
  Call ValidateDirectory
  !insertmacro RequireIdle
  SetOutPath "$INSTDIR"
  SetOverwrite on
  SetDetailsPrint textonly
  DetailPrint "正在安装工作台、模拟引擎与离线手册…"
  SetDetailsPrint listonly
  File /r "${APPDIR}\*"
  SetDetailsPrint both
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  FileOpen $0 "$INSTDIR\.grl-installed" w
  FileWrite $0 "Genshin-Rotation-Lab ${APPVERSION}"
  FileClose $0
  CreateShortcut "$SMPROGRAMS\${LINK}" "$INSTDIR\原神排轴.exe"
  WriteRegStr HKCU "${REGKEY}" "DisplayName" "原神排轴"
  WriteRegStr HKCU "${REGKEY}" "DisplayVersion" "${APPVERSION}"
  WriteRegStr HKCU "${REGKEY}" "Publisher" "Genshin Rotation Lab contributors"
  WriteRegStr HKCU "${REGKEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${REGKEY}" "DisplayIcon" "$INSTDIR\原神排轴.exe,0"
  WriteRegStr HKCU "${REGKEY}" "URLInfoAbout" "https://github.com/Poleheart/Genshin-Rotation-Lab"
  WriteRegStr HKCU "${REGKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${REGKEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${REGKEY}" "EstimatedSize" ${SIZEKB}
  WriteRegDWORD HKCU "${REGKEY}" "NoModify" 1
  WriteRegDWORD HKCU "${REGKEY}" "NoRepair" 1
SectionEnd

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  ReadRegStr $0 HKCU "${REGKEY}" "InstallLocation"
  StrCmp "$0" "$INSTDIR" 0 invalid
  IfFileExists "$INSTDIR\.grl-installed" done
invalid:
  MessageBox MB_OK|MB_ICONSTOP "无法确认当前安装目录。请从 Windows 的「已安装的应用」卸载原神排轴。" /SD IDOK
  SetErrorLevel 4
  Abort
done:
FunctionEnd

Section "Uninstall"
  !insertmacro RequireIdle
  SetOutPath "$TEMP"
  SetDetailsPrint textonly
  DetailPrint "正在移除程序文件，个人资料将保留…"
  SetDetailsPrint listonly
  !include "${LIST}"
  SetDetailsPrint both
  IfFileExists "$INSTDIR\原神排轴.exe" busy
  IfFileExists "$INSTDIR\原神排轴.dll" busy
  IfFileExists "$INSTDIR\engine\gcsim.exe" busy
  IfFileExists "$INSTDIR\engine\js\node.exe" busy
  ReadRegDWORD $0 HKCU "${REGKEY}" "DesktopLink"
  StrCmp $0 1 0 +2
  Delete "$DESKTOP\${LINK}"
  Delete "$SMPROGRAMS\${LINK}"
  DeleteRegKey HKCU "${REGKEY}"
  Delete "$INSTDIR\.grl-installed"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Goto done
busy:
  MessageBox MB_OK|MB_ICONSTOP "文件正在使用，请关闭工作台和相关连接后再次卸载。" /SD IDOK
  SetErrorLevel 5
  Abort
done:
SectionEnd
