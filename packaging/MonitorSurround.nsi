Unicode true
RequestExecutionLevel user
ManifestDPIAware true

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "Win\COM.nsh"

!ifndef VERSION
  !define VERSION "1.0.0"
!endif

!define APP_NAME "Monitor Surround"
!define APP_EXE "MonitorSurround.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MonitorSurround"
!define APP_DIR "$LOCALAPPDATA\Programs\MonitorSurround"
!define START_MENU_DIR "$SMPROGRAMS\Monitor Surround"
!define START_MENU_LINK "${START_MENU_DIR}\Monitor Surround.lnk"
!define DESKTOP_LINK "$DESKTOP\Monitor Surround.lnk"
!define LINK_DESCRIPTION "Monitor Surround 설치 프로그램에서 만든 바로 가기"

Name "${APP_NAME}"
OutFile "..\artifacts\MonitorSurround-Setup-x64.exe"
InstallDir "${APP_DIR}"
SetCompressor /SOLID lzma

VIProductVersion "${VERSION}.0"
VIFileVersion "${VERSION}.0"
VIAddVersionKey /LANG=1042 "ProductName" "${APP_NAME}"
VIAddVersionKey /LANG=1042 "FileDescription" "${APP_NAME} 설치 프로그램"
VIAddVersionKey /LANG=1042 "CompanyName" "${APP_NAME}"
VIAddVersionKey /LANG=1042 "LegalCopyright" ""
VIAddVersionKey /LANG=1042 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1042 "FileVersion" "${VERSION}"

!define MUI_ICON "..\assets\MonitorSurround.ico"
!define MUI_UNICON "..\assets\MonitorSurround.ico"
!define MUI_ABORTWARNING

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "Korean"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "Monitor Surround를 설치하려면 64비트 Windows가 필요합니다." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  SetShellVarContext current
  SetRegView 64
  StrCpy $INSTDIR "${APP_DIR}"
FunctionEnd

Section "Monitor Surround (필수)" AppSection
  SectionIn RO
  ClearErrors
  SetOutPath "$INSTDIR"
  IfErrors install_failed
  File "..\artifacts\publish\${APP_EXE}"
  IfErrors install_failed
  File "..\artifacts\publish\THIRD-PARTY-NOTICES.txt"
  IfErrors install_failed
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  IfErrors install_failed

  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayName" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "Publisher" "${APP_NAME}"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKCU "${UNINSTALL_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKCU "${UNINSTALL_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  IfErrors install_failed

  ${IfNot} ${FileExists} "${START_MENU_LINK}"
    CreateDirectory "${START_MENU_DIR}"
    CreateShortCut "${START_MENU_LINK}" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "${LINK_DESCRIPTION}"
    IfErrors install_failed
  ${EndIf}
  Goto install_done

install_failed:
  MessageBox MB_OK|MB_ICONSTOP "설치를 완료할 수 없습니다. Monitor Surround가 실행 중이면 종료한 후 다시 시도하세요." /SD IDOK
  SetErrorLevel 1
  Abort
install_done:
SectionEnd

Section /o "바탕 화면 바로 가기 만들기" DesktopSection
  SetShellVarContext all
  StrCpy $0 "${DESKTOP_LINK}"
  SetShellVarContext current
  ${IfNot} ${FileExists} "$0"
  ${AndIfNot} ${FileExists} "${DESKTOP_LINK}"
    ClearErrors
    CreateShortCut "${DESKTOP_LINK}" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "${LINK_DESCRIPTION}"
    ${If} ${Errors}
      MessageBox MB_OK|MB_ICONEXCLAMATION "바탕 화면 바로 가기를 만들 수 없습니다." /SD IDOK
    ${EndIf}
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${AppSection} "현재 사용자 계정에 Monitor Surround를 설치하고 시작 메뉴 바로 가기를 만듭니다."
  !insertmacro MUI_DESCRIPTION_TEXT ${DesktopSection} "같은 이름의 바로 가기가 없으면 바탕 화면에 바로 가기를 만듭니다."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "InstallLocation"
  ${If} $INSTDIR != "${APP_DIR}"
  ${OrIf} $INSTDIR != $0
    MessageBox MB_OK|MB_ICONSTOP "이 사용자 계정의 Monitor Surround 설치 위치를 확인할 수 없습니다." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
FunctionEnd

; $0 is the shortcut path. The description and target identify links created by this installer.
Function un.DeleteInstalledShortcut
  ${IfNot} ${FileExists} "$0"
    Return
  ${EndIf}

  !insertmacro ComHlpr_CreateInProcInstance ${CLSID_ShellLink} ${IID_IShellLink} r1 ""
  ${If} $1 P<> 0
    ${IUnknown::QueryInterface} $1 '("${IID_IPersistFile}",.r2)'
    ${If} $2 P<> 0
      ${IPersistFile::Load} $2 '(r0,${STGM_READ}).r3'
      ${If} $3 = 0
        ${IShellLink::GetDescription} $1 '(.r4,${NSIS_MAX_STRLEN}).r3'
        ${If} $3 = 0
        ${AndIf} $4 == "${LINK_DESCRIPTION}"
          ; SLGP_RAWPATH reads the stored target without resolving a missing file.
          ${IShellLink::GetPath} $1 '(.r4,${NSIS_MAX_STRLEN},0,4).r3'
          ExpandEnvStrings $4 "$4"
          ${If} $3 = 0
          ${AndIf} $4 == "$INSTDIR\${APP_EXE}"
            Delete "$0"
          ${EndIf}
        ${EndIf}
      ${EndIf}
      ${IUnknown::Release} $2 ""
    ${EndIf}
    ${IUnknown::Release} $1 ""
  ${EndIf}
FunctionEnd

Section "Uninstall"
  ; A running copy can lock the executable. Leave the uninstall registration available for retry.
  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
  ${If} ${FileExists} "$INSTDIR\${APP_EXE}"
  ${OrIf} ${FileExists} "$INSTDIR\THIRD-PARTY-NOTICES.txt"
    MessageBox MB_OK|MB_ICONSTOP "제거를 완료할 수 없습니다. Monitor Surround가 실행 중이면 종료한 후 다시 시도하세요." /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}

  StrCpy $0 "${START_MENU_LINK}"
  Call un.DeleteInstalledShortcut
  RMDir "${START_MENU_DIR}"
  StrCpy $0 "${DESKTOP_LINK}"
  Call un.DeleteInstalledShortcut

  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  DeleteRegKey HKCU "${UNINSTALL_KEY}"
SectionEnd
