Unicode true
RequestExecutionLevel user
ManifestDPIAware true

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"
!include "Win\COM.nsh"
!include "FileFunc.nsh"
!include "WinMessages.nsh"

!ifndef VERSION
  !define VERSION "1.2.1"
!endif

!define APP_NAME "Monitor Surround"
!define APP_EXE "MonitorSurround.exe"
!define UNINSTALL_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MonitorSurround"
!define APP_DIR "$LOCALAPPDATA\Programs\MonitorSurround"
!define START_MENU_DIR "$SMPROGRAMS\Monitor Surround"
!define START_MENU_LINK "${START_MENU_DIR}\Monitor Surround.lnk"
!define DESKTOP_LINK "$DESKTOP\Monitor Surround.lnk"
!define LINK_DESCRIPTION_KOREAN "Monitor Surround 설치 프로그램에서 만든 바로 가기"
!define LINK_DESCRIPTION_ENGLISH "Shortcut created by the Monitor Surround installer"
!define LINK_DESCRIPTION_JAPANESE "Monitor Surround インストーラーで作成されたショートカット"
!define LINK_DESCRIPTION_CHINESE "由 Monitor Surround 安装程序创建的快捷方式"

Name "${APP_NAME}"
OutFile "..\artifacts\MonitorSurround-Setup-x64.exe"
InstallDir "${APP_DIR}"
SetCompressor /SOLID lzma

VIProductVersion "${VERSION}.0"
VIFileVersion "${VERSION}.0"
!define MUI_ICON "..\assets\MonitorSurround.ico"
!define MUI_UNICON "..\assets\MonitorSurround.ico"
!define MUI_ABORTWARNING
!define MUI_LANGDLL_ALLLANGUAGES
!define MUI_LANGDLL_WINDOWTITLE "$(LanguageTitle)"
!define MUI_LANGDLL_INFO "$(LanguagePrompt)"

Var InstalledVersion
Var WelcomeText
Var LaunchAfterInstall

!define MUI_WELCOMEPAGE_TEXT "$WelcomeText"
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "English"
!insertmacro MUI_LANGUAGE "Korean"
!insertmacro MUI_LANGUAGE "Japanese"
!insertmacro MUI_LANGUAGE "SimpChinese"

!macro InstallerVersionKeys Language Description
  VIAddVersionKey /LANG=${LANG_${Language}} "ProductName" "${APP_NAME}"
  VIAddVersionKey /LANG=${LANG_${Language}} "FileDescription" "${Description}"
  VIAddVersionKey /LANG=${LANG_${Language}} "CompanyName" "${APP_NAME}"
  VIAddVersionKey /LANG=${LANG_${Language}} "LegalCopyright" ""
  VIAddVersionKey /LANG=${LANG_${Language}} "ProductVersion" "${VERSION}"
  VIAddVersionKey /LANG=${LANG_${Language}} "FileVersion" "${VERSION}"
!macroend
!insertmacro InstallerVersionKeys ENGLISH "${APP_NAME} Setup"
!insertmacro InstallerVersionKeys KOREAN "${APP_NAME} 설치 프로그램"
!insertmacro InstallerVersionKeys JAPANESE "${APP_NAME} セットアップ"
!insertmacro InstallerVersionKeys SIMPCHINESE "${APP_NAME} 安装程序"

LangString LanguageTitle ${LANG_ENGLISH} "Monitor Surround Language"
LangString LanguageTitle ${LANG_KOREAN} "Monitor Surround 언어 선택"
LangString LanguageTitle ${LANG_JAPANESE} "Monitor Surround の言語"
LangString LanguageTitle ${LANG_SIMPCHINESE} "Monitor Surround 语言"

LangString LanguagePrompt ${LANG_ENGLISH} "Select a language."
LangString LanguagePrompt ${LANG_KOREAN} "사용할 언어를 선택하세요."
LangString LanguagePrompt ${LANG_JAPANESE} "使用する言語を選択してください。"
LangString LanguagePrompt ${LANG_SIMPCHINESE} "请选择语言。"

LangString AppSectionName ${LANG_ENGLISH} "Monitor Surround (required)"
LangString AppSectionName ${LANG_KOREAN} "Monitor Surround (필수)"
LangString AppSectionName ${LANG_JAPANESE} "Monitor Surround (必須)"
LangString AppSectionName ${LANG_SIMPCHINESE} "Monitor Surround（必选）"

LangString AppSectionDescription ${LANG_ENGLISH} "Installs Monitor Surround for the current user and creates a Start menu shortcut."
LangString AppSectionDescription ${LANG_KOREAN} "현재 사용자 계정에 Monitor Surround를 설치하고 시작 메뉴 바로 가기를 만듭니다."
LangString AppSectionDescription ${LANG_JAPANESE} "現在のユーザーに Monitor Surround をインストールし、スタート メニューにショートカットを作成します。"
LangString AppSectionDescription ${LANG_SIMPCHINESE} "为当前用户安装 Monitor Surround，并在开始菜单中创建快捷方式。"

LangString DesktopSectionName ${LANG_ENGLISH} "Create a desktop shortcut"
LangString DesktopSectionName ${LANG_KOREAN} "바탕 화면 바로 가기 만들기"
LangString DesktopSectionName ${LANG_JAPANESE} "デスクトップにショートカットを作成"
LangString DesktopSectionName ${LANG_SIMPCHINESE} "创建桌面快捷方式"

LangString DesktopSectionDescription ${LANG_ENGLISH} "Creates a desktop shortcut if a shortcut with the same name does not already exist."
LangString DesktopSectionDescription ${LANG_KOREAN} "같은 이름의 바로 가기가 없으면 바탕 화면에 바로 가기를 만듭니다."
LangString DesktopSectionDescription ${LANG_JAPANESE} "同じ名前のショートカットがなければ、デスクトップにショートカットを作成します。"
LangString DesktopSectionDescription ${LANG_SIMPCHINESE} "如果没有同名快捷方式，则在桌面上创建快捷方式。"

LangString ShortcutDescription ${LANG_ENGLISH} "${LINK_DESCRIPTION_ENGLISH}"
LangString ShortcutDescription ${LANG_KOREAN} "${LINK_DESCRIPTION_KOREAN}"
LangString ShortcutDescription ${LANG_JAPANESE} "${LINK_DESCRIPTION_JAPANESE}"
LangString ShortcutDescription ${LANG_SIMPCHINESE} "${LINK_DESCRIPTION_CHINESE}"

LangString Requires64BitWindows ${LANG_ENGLISH} "Monitor Surround requires 64-bit Windows."
LangString Requires64BitWindows ${LANG_KOREAN} "Monitor Surround를 설치하려면 64비트 Windows가 필요합니다."
LangString Requires64BitWindows ${LANG_JAPANESE} "Monitor Surround のインストールには 64 ビット版 Windows が必要です。"
LangString Requires64BitWindows ${LANG_SIMPCHINESE} "安装 Monitor Surround 需要 64 位 Windows。"

LangString InstallFailed ${LANG_ENGLISH} "Setup could not finish. If Monitor Surround is running, close it and try again."
LangString InstallFailed ${LANG_KOREAN} "설치를 완료할 수 없습니다. Monitor Surround가 실행 중이면 종료한 후 다시 시도하세요."
LangString InstallFailed ${LANG_JAPANESE} "インストールを完了できませんでした。Monitor Surround が実行中の場合は、終了してから再試行してください。"
LangString InstallFailed ${LANG_SIMPCHINESE} "无法完成安装。如果 Monitor Surround 正在运行，请关闭后重试。"

LangString DesktopShortcutFailed ${LANG_ENGLISH} "The desktop shortcut could not be created."
LangString DesktopShortcutFailed ${LANG_KOREAN} "바탕 화면 바로 가기를 만들 수 없습니다."
LangString DesktopShortcutFailed ${LANG_JAPANESE} "デスクトップにショートカットを作成できませんでした。"
LangString DesktopShortcutFailed ${LANG_SIMPCHINESE} "无法创建桌面快捷方式。"

LangString UninstallLocationMissing ${LANG_ENGLISH} "The Monitor Surround installation for this user could not be located."
LangString UninstallLocationMissing ${LANG_KOREAN} "이 사용자 계정의 Monitor Surround 설치 위치를 확인할 수 없습니다."
LangString UninstallLocationMissing ${LANG_JAPANESE} "このユーザー アカウントの Monitor Surround のインストール先を確認できませんでした。"
LangString UninstallLocationMissing ${LANG_SIMPCHINESE} "无法找到当前用户的 Monitor Surround 安装位置。"

LangString UninstallFailed ${LANG_ENGLISH} "Uninstall could not finish. If Monitor Surround is running, close it and try again."
LangString UninstallFailed ${LANG_KOREAN} "제거를 완료할 수 없습니다. Monitor Surround가 실행 중이면 종료한 후 다시 시도하세요."
LangString UninstallFailed ${LANG_JAPANESE} "アンインストールを完了できませんでした。Monitor Surround が実行中の場合は、終了してから再試行してください。"
LangString UninstallFailed ${LANG_SIMPCHINESE} "无法完成卸载。如果 Monitor Surround 正在运行，请关闭后重试。"

LangString FreshWelcomeText ${LANG_ENGLISH} "Setup will install ${APP_NAME} ${VERSION} on your computer.$\r$\n$\r$\nClick Next to continue."
LangString FreshWelcomeText ${LANG_KOREAN} "${APP_NAME} ${VERSION}을(를) 컴퓨터에 설치합니다.$\r$\n$\r$\n계속하려면 [다음]을 클릭하세요."
LangString FreshWelcomeText ${LANG_JAPANESE} "${APP_NAME} ${VERSION} をコンピューターにインストールします。$\r$\n$\r$\n続行するには [次へ] をクリックしてください。"
LangString FreshWelcomeText ${LANG_SIMPCHINESE} "安装程序将在您的计算机上安装 ${APP_NAME} ${VERSION}。$\r$\n$\r$\n单击“下一步”继续。"

LangString UpgradeWelcomeText ${LANG_ENGLISH} "Setup detected ${APP_NAME} $InstalledVersion and will update it to ${VERSION}.$\r$\n$\r$\nYour saved speaker layout and language settings will be preserved. If ${APP_NAME} is running, Setup will close it automatically.$\r$\n$\r$\nClick Next to continue."
LangString UpgradeWelcomeText ${LANG_KOREAN} "설치된 ${APP_NAME} $InstalledVersion을(를) ${VERSION} 버전으로 업데이트합니다.$\r$\n$\r$\n저장된 스피커 배치와 언어 설정은 그대로 유지되며, 실행 중인 앱은 자동으로 종료됩니다.$\r$\n$\r$\n계속하려면 [다음]을 클릭하세요."
LangString UpgradeWelcomeText ${LANG_JAPANESE} "インストール済みの ${APP_NAME} $InstalledVersion を ${VERSION} にアップデートします。$\r$\n$\r$\n保存されたスピーカー配置と言語設定は保持され、実行中のアプリは自動的に終了します。$\r$\n$\r$\n続行するには [次へ] をクリックしてください。"
LangString UpgradeWelcomeText ${LANG_SIMPCHINESE} "检测到已安装的 ${APP_NAME} $InstalledVersion，将升级到 ${VERSION}。$\r$\n$\r$\n您保存的扬声器布局和语言设置将被保留，正在运行的应用将自动关闭。$\r$\n$\r$\n单击“下一步”继续。"

LangString RunningAppForceClose ${LANG_ENGLISH} "${APP_NAME} is still running and could not be closed gracefully. Force-close it now to continue?"
LangString RunningAppForceClose ${LANG_KOREAN} "${APP_NAME}가 아직 실행 중이어서 정상 종료되지 않았습니다. 강제로 종료하고 계속할까요?"
LangString RunningAppForceClose ${LANG_JAPANESE} "${APP_NAME} がまだ実行中で正常に終了できませんでした。強制終了して続行しますか？"
LangString RunningAppForceClose ${LANG_SIMPCHINESE} "${APP_NAME} 仍在运行且未能正常关闭。是否强制关闭以继续？"

!insertmacro MUI_RESERVEFILE_LANGDLL

!macro SelectLanguage
  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "InstallerLanguage"
  ${If} $0 != ""
    StrCpy $LANGUAGE $0
  ${EndIf}
  !insertmacro MUI_LANGDLL_DISPLAY
!macroend

!macro DefineCloseRunningApp UN FAIL_MSG
Function ${UN}IsAppLocked
  ${IfNot} ${FileExists} "$INSTDIR\${APP_EXE}"
    Push 0
    Return
  ${EndIf}
  System::Call 'kernel32::CreateFileW(w "$INSTDIR\${APP_EXE}", i 0x40000000, i 0, p 0, i 3, i 0, p 0) p .r0'
  ${If} $0 P<> -1
    ${If} $0 P<> 0
      System::Call 'kernel32::CloseHandle(p r0)'
    ${EndIf}
    Push 0
  ${Else}
    Push 1
  ${EndIf}
FunctionEnd

Function ${UN}WaitUntilUnlocked
  StrCpy $1 0
  ${DoWhile} $1 < 40
    Call ${UN}IsAppLocked
    Pop $0
    ${If} $0 = 0
      Push 0
      Return
    ${EndIf}
    Sleep 100
    IntOp $1 $1 + 1
  ${Loop}
  Push 1
FunctionEnd

Function ${UN}CloseRunningApp
  Call ${UN}IsAppLocked
  Pop $0
  ${If} $0 = 0
    Return
  ${EndIf}

  FindWindow $2 "" "${APP_NAME}"
  ${If} $2 P<> 0
  ${AndIf} $2 P<> $HWNDPARENT
    SendMessage $2 ${WM_CLOSE} 0 0 /TIMEOUT=1000
  ${EndIf}
  nsExec::Exec '"$SYSDIR\taskkill.exe" /IM ${APP_EXE}'
  Pop $3

  Call ${UN}WaitUntilUnlocked
  Pop $0
  ${If} $0 = 0
    Return
  ${EndIf}

  ${If} ${Cmd} `MessageBox MB_YESNO|MB_ICONEXCLAMATION "$(RunningAppForceClose)" /SD IDYES IDYES`
    nsExec::Exec '"$SYSDIR\taskkill.exe" /F /IM ${APP_EXE}'
    Pop $3
    Call ${UN}WaitUntilUnlocked
    Pop $0
    ${If} $0 = 0
      Return
    ${EndIf}
  ${EndIf}

  MessageBox MB_OK|MB_ICONSTOP "$(${FAIL_MSG})" /SD IDOK
  SetErrorLevel 1
  Abort
FunctionEnd
!macroend

!insertmacro DefineCloseRunningApp "" "InstallFailed"

Function .onInit
  SetShellVarContext current
  SetRegView 64
  !insertmacro SelectLanguage
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "$(Requires64BitWindows)" /SD IDOK
    SetErrorLevel 1
    Abort
  ${EndIf}
  StrCpy $INSTDIR "${APP_DIR}"
  ReadRegStr $InstalledVersion HKCU "${UNINSTALL_KEY}" "DisplayVersion"
  ${If} $InstalledVersion != ""
    StrCpy $WelcomeText "$(UpgradeWelcomeText)"
  ${Else}
    StrCpy $WelcomeText "$(FreshWelcomeText)"
  ${EndIf}
  ${GetParameters} $0
  ClearErrors
  ${GetOptions} "$0" "/RUN" $1
  ${IfNot} ${Errors}
    StrCpy $LaunchAfterInstall "1"
  ${Else}
    StrCpy $LaunchAfterInstall "0"
  ${EndIf}
FunctionEnd

Section "$(AppSectionName)" AppSection
  SectionIn RO
  Call CloseRunningApp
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
  WriteRegStr HKCU "${UNINSTALL_KEY}" "InstallerLanguage" "$LANGUAGE"
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "NoRepair" 1
  SectionGetSize ${AppSection} $0
  WriteRegDWORD HKCU "${UNINSTALL_KEY}" "EstimatedSize" $0
  IfErrors install_failed

  ${IfNot} ${FileExists} "${START_MENU_LINK}"
    CreateDirectory "${START_MENU_DIR}"
    CreateShortCut "${START_MENU_LINK}" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "$(ShortcutDescription)"
    IfErrors install_failed
  ${EndIf}
  Goto install_done

install_failed:
  MessageBox MB_OK|MB_ICONSTOP "$(InstallFailed)" /SD IDOK
  SetErrorLevel 1
  Abort
install_done:
SectionEnd

Function .onInstSuccess
  ${If} ${Silent}
  ${AndIf} $LaunchAfterInstall == "1"
    Exec '"$INSTDIR\${APP_EXE}"'
  ${EndIf}
FunctionEnd

Section /o "$(DesktopSectionName)" DesktopSection
  SetShellVarContext all
  StrCpy $0 "${DESKTOP_LINK}"
  SetShellVarContext current
  ${IfNot} ${FileExists} "$0"
  ${AndIfNot} ${FileExists} "${DESKTOP_LINK}"
    ClearErrors
    CreateShortCut "${DESKTOP_LINK}" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0 SW_SHOWNORMAL "" "$(ShortcutDescription)"
    ${If} ${Errors}
      MessageBox MB_OK|MB_ICONEXCLAMATION "$(DesktopShortcutFailed)" /SD IDOK
    ${EndIf}
  ${EndIf}
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${AppSection} "$(AppSectionDescription)"
  !insertmacro MUI_DESCRIPTION_TEXT ${DesktopSection} "$(DesktopSectionDescription)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

!insertmacro DefineCloseRunningApp "un." "UninstallFailed"

Function un.onInit
  SetShellVarContext current
  SetRegView 64
  !insertmacro SelectLanguage
  ReadRegStr $0 HKCU "${UNINSTALL_KEY}" "InstallLocation"
  ${If} $INSTDIR != "${APP_DIR}"
  ${OrIf} $INSTDIR != $0
    MessageBox MB_OK|MB_ICONSTOP "$(UninstallLocationMissing)" /SD IDOK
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
          ; Links can come from an earlier installation in a different language.
          ${If} $4 == "${LINK_DESCRIPTION_KOREAN}"
          ${OrIf} $4 == "${LINK_DESCRIPTION_ENGLISH}"
          ${OrIf} $4 == "${LINK_DESCRIPTION_JAPANESE}"
          ${OrIf} $4 == "${LINK_DESCRIPTION_CHINESE}"
            ; SLGP_RAWPATH reads the stored target without resolving a missing file.
            ${IShellLink::GetPath} $1 '(.r4,${NSIS_MAX_STRLEN},0,4).r3'
            ExpandEnvStrings $4 "$4"
            ${If} $3 = 0
            ${AndIf} $4 == "$INSTDIR\${APP_EXE}"
              Delete "$0"
            ${EndIf}
          ${EndIf}
        ${EndIf}
      ${EndIf}
      ${IUnknown::Release} $2 ""
    ${EndIf}
    ${IUnknown::Release} $1 ""
  ${EndIf}
FunctionEnd

Section "Uninstall"
  Call un.CloseRunningApp
  ; A running copy can lock the executable. Leave the uninstall registration available for retry.
  Delete "$INSTDIR\${APP_EXE}"
  Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
  ${If} ${FileExists} "$INSTDIR\${APP_EXE}"
  ${OrIf} ${FileExists} "$INSTDIR\THIRD-PARTY-NOTICES.txt"
    MessageBox MB_OK|MB_ICONSTOP "$(UninstallFailed)" /SD IDOK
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
