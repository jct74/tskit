using System;
using System.Collections.Generic;
using System.Text;
using TsSuite.Shared;

namespace TsSuite.Builder
{
    public static class AutoItGenerator
    {
        public static string EscapeAu3(string s)
        {
            if (s == null)
            {
                return "";
            }
            string escaped = s.Replace("\"", "\"\"");
            escaped = escaped.Replace("\r\n", "\" & @CRLF & \"");
            escaped = escaped.Replace("\n", "\" & @LF & \"");
            escaped = escaped.Replace("\r", "\" & @CR & \"");
            return escaped;
        }

        public static string GenerateScript(TsProject project, bool isDebug, string gameSlug)
        {
            if (project == null)
            {
                project = new TsProject();
            }
            if (string.IsNullOrEmpty(gameSlug))
            {
                gameSlug = TsProject.Slugify(project.gameName);
            }

            string gameName = string.IsNullOrEmpty(project.gameName) ? "MyGame" : project.gameName;
            string modeLabel = isDebug ? "DEBUG (writes log)" : "RELEASE (no log)";
            string abortHotkey = (project.build != null && !string.IsNullOrEmpty(project.build.abortHotkey))
                ? project.build.abortHotkey.Trim()
                : "{PAUSE}";

            List<DeviceRow> enabledRows = new List<DeviceRow>();
            if (project.rows != null)
            {
                for (int i = 0; i < project.rows.Count; i++)
                {
                    if (project.rows[i] != null && project.rows[i].enabled)
                    {
                        enabledRows.Add(project.rows[i]);
                    }
                }
            }

            List<ColumnDef> columns = project.columns != null ? project.columns : new List<ColumnDef>();
            List<TsStep> steps = project.steps != null ? project.steps : new List<TsStep>();
            List<string> launches = project.launches != null ? project.launches : new List<string>();
            PreflightSettings preflight = project.preflight != null ? project.preflight : new PreflightSettings();

            bool hasLaunchStep = false;
            for (int i = 0; i < steps.Count; i++)
            {
                if (steps[i] != null && string.Equals(steps[i].type, "launch", StringComparison.OrdinalIgnoreCase))
                {
                    hasLaunchStep = true;
                    break;
                }
            }

            StringBuilder sb = new StringBuilder(16384);

            // Header
            sb.AppendLine("#RequireAdmin");
            sb.AppendLine("; ============================================================================");
            sb.AppendLine("; Game:       " + gameName);
            sb.AppendLine("; Mode:       " + modeLabel);
            sb.AppendLine("; Slug:       " + gameSlug);
            sb.AppendLine("; Generated:  " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            sb.AppendLine("; ============================================================================");
            sb.AppendLine();

            // DPI & Options
            sb.AppendLine("DllCall(\"user32.dll\", \"bool\", \"SetProcessDPIAware\")");
            sb.AppendLine("Opt(\"MouseCoordMode\", 1)");
            sb.AppendLine("Opt(\"WinTitleMatchMode\", 2)");
            sb.AppendLine("Opt(\"SendKeyDelay\", 25)");
            sb.AppendLine();

            // Constants
            sb.AppendLine("Global Const $TS_GAME_NAME = \"" + EscapeAu3(gameName) + "\"");
            sb.AppendLine("Global Const $TS_GAME_SLUG = \"" + EscapeAu3(gameSlug) + "\"");
            sb.AppendLine("Global Const $TS_DEBUG = " + (isDebug ? "True" : "False"));
            sb.AppendLine("Global Const $TS_LOG_FILE = @ScriptDir & \"\\bugts-\" & $TS_GAME_SLUG & \".log\"");
            sb.AppendLine();

            // Runtime CLI argument state (-game:x -account:y -timings:[a,b,c,d] -tuner:x -credover:"x","y")
            sb.AppendLine("Global $g_sArgGame = \"\"");
            sb.AppendLine("Global $g_sArgAccount = \"\"");
            sb.AppendLine("Global $g_sArgTimings = \"\"");
            sb.AppendLine("Global $g_iTuner = 100");
            sb.AppendLine("Global $g_iAccountRow = -1");
            sb.AppendLine("Global $g_aTimingOverrides[0]");
            sb.AppendLine("Global $g_sCredOverUser = \"\"");
            sb.AppendLine("Global $g_sCredOverPass = \"\"");
            sb.AppendLine("Global $g_bNoBlock = False");
            sb.AppendLine();

            // Cleanup & abort hotkey
            sb.AppendLine("OnAutoItExitRegister(\"_TsCleanup\")");
            sb.AppendLine("Global $g_sAbortHotkey = \"" + EscapeAu3(abortHotkey) + "\"");
            sb.AppendLine("If HotKeySet($g_sAbortHotkey, \"_TsAbort\") = 0 Then");
            sb.AppendLine("    $g_sAbortHotkey = \"^{PAUSE}\"");
            sb.AppendLine("    HotKeySet($g_sAbortHotkey, \"_TsAbort\")");
            sb.AppendLine("EndIf");
            sb.AppendLine();

            // Invoke main
            sb.AppendLine("_TsMain()");
            sb.AppendLine("Exit 0");
            sb.AppendLine();

            // Helper functions
            sb.AppendLine("Func _TsCleanup()");
            sb.AppendLine("    BlockInput(0)");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsAbort()");
            sb.AppendLine("    BlockInput(0)");
            sb.AppendLine("    _TsLog(\"ABORTED by emergency hotkey (\" & $g_sAbortHotkey & \")\")");
            sb.AppendLine("    Exit 130");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsComErr($oError)");
            sb.AppendLine("    ; Suppress WMI COM errors so identity lookup continues gracefully");
            sb.AppendLine("    #forceref $oError");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsLog($msg)");
            sb.AppendLine("    If Not $TS_DEBUG Then Return");
            sb.AppendLine("    Local $hFile = FileOpen($TS_LOG_FILE, 1 + 256)");
            sb.AppendLine("    If $hFile = -1 Then Return");
            sb.AppendLine("    Local $sLine = \"[\" & @YEAR & \"-\" & @MON & \"-\" & @MDAY & \" \" & @HOUR & \":\" & @MIN & \":\" & @SEC & \".\" & @MSEC & \"] \" & $msg & @CRLF");
            sb.AppendLine("    FileWrite($hFile, $sLine)");
            sb.AppendLine("    FileClose($hFile)");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsApplyTuner($ms)");
            sb.AppendLine("    If $ms <= 0 Then Return 0");
            sb.AppendLine("    If $g_iTuner <= 0 Then Return $ms");
            sb.AppendLine("    Return Round($ms * $g_iTuner / 100)");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsSleep($ms)");
            sb.AppendLine("    $ms = _TsApplyTuner($ms)");
            sb.AppendLine("    If $ms <= 0 Then Return");
            sb.AppendLine("    Local $hTimer = TimerInit()");
            sb.AppendLine("    While TimerDiff($hTimer) < $ms");
            sb.AppendLine("        Local $rem = $ms - TimerDiff($hTimer)");
            sb.AppendLine("        If $rem <= 0 Then ExitLoop");
            sb.AppendLine("        If $rem > 50 Then");
            sb.AppendLine("            Sleep(50)");
            sb.AppendLine("        Else");
            sb.AppendLine("            Sleep(Ceiling($rem))");
            sb.AppendLine("        EndIf");
            sb.AppendLine("    WEnd");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsParseArgs()");
            sb.AppendLine("    For $i = 1 To $CmdLine[0]");
            sb.AppendLine("        Local $sArg = StringStripWS($CmdLine[$i], 3)");
            sb.AppendLine("        If StringLeft($sArg, 2) = \"--\" Then $sArg = StringTrimLeft($sArg, 1)");
            sb.AppendLine("        If StringLower($sArg) = \"-noblock\" Then");
            sb.AppendLine("            $g_bNoBlock = True");
            sb.AppendLine("            ContinueLoop");
            sb.AppendLine("        EndIf");
            sb.AppendLine("        Local $iColon = StringInStr($sArg, \":\")");
            sb.AppendLine("        If $iColon <= 1 Then ContinueLoop");
            sb.AppendLine("        Local $sKey = StringLower(StringLeft($sArg, $iColon - 1))");
            sb.AppendLine("        Local $sVal = StringMid($sArg, $iColon + 1)");
            sb.AppendLine("        Switch $sKey");
            sb.AppendLine("            Case \"-game\"");
            sb.AppendLine("                $g_sArgGame = StringStripWS($sVal, 3)");
            sb.AppendLine("            Case \"-account\"");
            sb.AppendLine("                $g_sArgAccount = StringStripWS($sVal, 3)");
            sb.AppendLine("            Case \"-timings\"");
            sb.AppendLine("                $g_sArgTimings = StringStripWS($sVal, 3)");
            sb.AppendLine("                Local $sClean = StringStripWS($sVal, 3)");
            sb.AppendLine("                If StringLeft($sClean, 1) = \"[\" Then $sClean = StringTrimLeft($sClean, 1)");
            sb.AppendLine("                If StringRight($sClean, 1) = \"]\" Then $sClean = StringTrimRight($sClean, 1)");
            sb.AppendLine("                If $sClean <> \"\" Then");
            sb.AppendLine("                    $g_aTimingOverrides = StringSplit($sClean, \",\", 2)");
            sb.AppendLine("                EndIf");
            sb.AppendLine("            Case \"-tuner\"");
            sb.AppendLine("                Local $iT = Int(Number($sVal))");
            sb.AppendLine("                If $iT > 0 Then");
            sb.AppendLine("                    $g_iTuner = $iT");
            sb.AppendLine("                Else");
            sb.AppendLine("                    $g_iTuner = 100");
            sb.AppendLine("                EndIf");
            sb.AppendLine("            Case \"-credover\"");
            sb.AppendLine("                Local $iComma = StringInStr($sVal, \",\")");
            sb.AppendLine("                If $iComma > 0 Then");
            sb.AppendLine("                    $g_sCredOverUser = StringStripWS(StringLeft($sVal, $iComma - 1), 3)");
            sb.AppendLine("                    $g_sCredOverPass = StringStripWS(StringMid($sVal, $iComma + 1), 3)");
            sb.AppendLine("                    If StringLeft($g_sCredOverUser, 1) = '\"' And StringRight($g_sCredOverUser, 1) = '\"' Then $g_sCredOverUser = StringTrimLeft(StringTrimRight($g_sCredOverUser, 1), 1)");
            sb.AppendLine("                    If StringLeft($g_sCredOverPass, 1) = '\"' And StringRight($g_sCredOverPass, 1) = '\"' Then $g_sCredOverPass = StringTrimLeft(StringTrimRight($g_sCredOverPass, 1), 1)");
            sb.AppendLine("                Else");
            sb.AppendLine("                    $g_sCredOverUser = StringStripWS($sVal, 3)");
            sb.AppendLine("                EndIf");
            sb.AppendLine("        EndSwitch");
            sb.AppendLine("    Next");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // Row ID lookup table for -account:y override
            sb.AppendLine("Func _TsMatchAccount($accountId)");
            sb.AppendLine("    If $accountId = \"\" Then Return -1");
            sb.AppendLine("    Local $sTarget = StringUpper(StringStripWS($accountId, 3))");
            for (int r = 0; r < enabledRows.Count; r++)
            {
                string rowId = (enabledRows[r].id ?? "").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(rowId))
                {
                    sb.AppendLine(string.Format("    If $sTarget = \"{0}\" Then Return {1}", EscapeAu3(rowId), r));
                }
                string userVal = enabledRows[r].GetValue("username").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(userVal))
                {
                    sb.AppendLine(string.Format("    If $sTarget = \"{0}\" Then Return {1}", EscapeAu3(userVal), r));
                }
                string acctVal = enabledRows[r].GetValue("account").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(acctVal))
                {
                    sb.AppendLine(string.Format("    If $sTarget = \"{0}\" Then Return {1}", EscapeAu3(acctVal), r));
                }
            }
            sb.AppendLine("    Return -1");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsGetTimingOverride($colKey)");
            sb.AppendLine("    Local $iCount = UBound($g_aTimingOverrides)");
            sb.AppendLine("    If $iCount = 0 Then Return \"\"");
            sb.AppendLine("    Local $k = StringLower(StringStripWS($colKey, 3))");
            sb.AppendLine("    Local $iIdx = -1");
            sb.AppendLine("    If $k = \"shortwait\" Then");
            sb.AppendLine("        $iIdx = 0");
            sb.AppendLine("    ElseIf $k = \"prepasswait\" Then");
            sb.AppendLine("        $iIdx = 1");
            sb.AppendLine("    ElseIf StringLeft($k, 6) = \"timing\" Then");
            sb.AppendLine("        Local $sNum = StringMid($k, 7)");
            sb.AppendLine("        If StringRegExp($sNum, \"^[0-9]+$\") Then $iIdx = Int($sNum)");
            sb.AppendLine("    EndIf");
            sb.AppendLine("    If $iIdx >= 0 And $iIdx < $iCount Then");
            sb.AppendLine("        Return StringStripWS($g_aTimingOverrides[$iIdx], 3)");
            sb.AppendLine("    EndIf");
            sb.AppendLine("    Return \"\"");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsGetEffectiveParam($rowIdx, $colKey)");
            sb.AppendLine("    Local $k = StringLower($colKey)");
            sb.AppendLine("    If $k = \"username\" And $g_sCredOverUser <> \"\" Then Return $g_sCredOverUser");
            sb.AppendLine("    If $k = \"password\" And $g_sCredOverPass <> \"\" Then Return $g_sCredOverPass");
            sb.AppendLine("    If $g_iAccountRow >= 0 And ($k = \"username\" Or $k = \"password\") Then");
            sb.AppendLine("        Return _TsGetParam($g_iAccountRow, $colKey)");
            sb.AppendLine("    EndIf");
            sb.AppendLine("    Local $sTimingOv = _TsGetTimingOverride($colKey)");
            sb.AppendLine("    If $sTimingOv <> \"\" Then Return $sTimingOv");
            sb.AppendLine("    Return _TsGetParam($rowIdx, $colKey)");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsResolveGameUri($gameKey)");
            sb.AppendLine("    If $gameKey = \"\" Then Return \"\"");
            sb.AppendLine("    Local $k = StringLower(StringStripWS($gameKey, 3))");
            sb.AppendLine("    Switch $k");
            if (project.gameUris != null)
            {
                foreach (KeyValuePair<string, string> kv in project.gameUris)
                {
                    if (!string.IsNullOrEmpty(kv.Key) && !string.IsNullOrEmpty(kv.Value))
                    {
                        sb.AppendLine(string.Format("        Case \"{0}\"", EscapeAu3(kv.Key.Trim().ToLowerInvariant())));
                        sb.AppendLine(string.Format("            Return \"{0}\"", EscapeAu3(kv.Value)));
                    }
                }
            }
            sb.AppendLine("    EndSwitch");
            sb.AppendLine("    Return \"\"");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsNormalizeMac($raw)");
            sb.AppendLine("    If $raw = \"\" Then Return \"\"");
            sb.AppendLine("    Local $s = StringUpper(StringRegExpReplace($raw, \"[^0-9A-Fa-f]\", \"\"))");
            sb.AppendLine("    If $s = \"\" Then Return \"\"");
            sb.AppendLine("    If StringRegExp($s, \"^0+$\") Then Return \"\"");
            sb.AppendLine("    Return $s");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsFormatMacs($macPipeList)");
            sb.AppendLine("    If $macPipeList = \"\" Then Return \"(none)\"");
            sb.AppendLine("    Local $aParts = StringSplit($macPipeList, \"|\", 2)");
            sb.AppendLine("    Local $sOut = \"\"");
            sb.AppendLine("    For $i = 0 To UBound($aParts) - 1");
            sb.AppendLine("        Local $m = $aParts[$i]");
            sb.AppendLine("        If $m = \"\" Then ContinueLoop");
            sb.AppendLine("        If StringLen($m) = 12 Then");
            sb.AppendLine("            $m = StringMid($m, 1, 2) & \":\" & StringMid($m, 3, 2) & \":\" & StringMid($m, 5, 2) & \":\" & StringMid($m, 7, 2) & \":\" & StringMid($m, 9, 2) & \":\" & StringMid($m, 11, 2)");
            sb.AppendLine("        EndIf");
            sb.AppendLine("        If $sOut <> \"\" Then $sOut &= \", \"");
            sb.AppendLine("        $sOut &= $m");
            sb.AppendLine("    Next");
            sb.AppendLine("    If $sOut = \"\" Then Return \"(none)\"");
            sb.AppendLine("    Return $sOut");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsMacListContains($macPipeList, $normMac)");
            sb.AppendLine("    If $macPipeList = \"\" Or $normMac = \"\" Then Return False");
            sb.AppendLine("    Return StringInStr(\"|\" & $macPipeList & \"|\", \"|\" & $normMac & \"|\") > 0");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            sb.AppendLine("Func _TsRowMatchesMac($rowMacField, $macPipeList)");
            sb.AppendLine("    If $rowMacField = \"\" Or $macPipeList = \"\" Then Return False");
            sb.AppendLine("    Local $sClean = StringReplace($rowMacField, \",\", \";\")");
            sb.AppendLine("    Local $aTokens = StringSplit($sClean, \";\", 2)");
            sb.AppendLine("    For $i = 0 To UBound($aTokens) - 1");
            sb.AppendLine("        Local $norm = _TsNormalizeMac($aTokens[$i])");
            sb.AppendLine("        If $norm <> \"\" And _TsMacListContains($macPipeList, $norm) Then Return True");
            sb.AppendLine("    Next");
            sb.AppendLine("    Return False");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // WMI Host Identity
            sb.AppendLine("Func _TsGetHostIdentity(ByRef $hostName, ByRef $macPipeList, ByRef $uuid)");
            sb.AppendLine("    $hostName = @ComputerName");
            sb.AppendLine("    $macPipeList = \"\"");
            sb.AppendLine("    $uuid = \"\"");
            sb.AppendLine();
            sb.AppendLine("    Local $oErr = ObjEvent(\"AutoIt.Error\", \"_TsComErr\")");
            sb.AppendLine("    #forceref $oErr");
            sb.AppendLine("    Local $oWMI = ObjGet(\"winmgmts:\\\\.\\root\\CIMV2\")");
            sb.AppendLine("    If Not IsObj($oWMI) Then Return");
            sb.AppendLine();
            sb.AppendLine("    Local $colAdapters = $oWMI.ExecQuery(\"SELECT MACAddress FROM Win32_NetworkAdapter WHERE MACAddress IS NOT NULL\")");
            sb.AppendLine("    If IsObj($colAdapters) Then");
            sb.AppendLine("        For $oItem In $colAdapters");
            sb.AppendLine("            Local $m = _TsNormalizeMac(String($oItem.MACAddress))");
            sb.AppendLine("            If $m <> \"\" And Not _TsMacListContains($macPipeList, $m) Then");
            sb.AppendLine("                If $macPipeList <> \"\" Then $macPipeList &= \"|\"");
            sb.AppendLine("                $macPipeList &= $m");
            sb.AppendLine("            EndIf");
            sb.AppendLine("        Next");
            sb.AppendLine("    EndIf");
            sb.AppendLine();
            sb.AppendLine("    Local $colConfigs = $oWMI.ExecQuery(\"SELECT MACAddress FROM Win32_NetworkAdapterConfiguration WHERE IPEnabled = True\")");
            sb.AppendLine("    If IsObj($colConfigs) Then");
            sb.AppendLine("        For $oCfg In $colConfigs");
            sb.AppendLine("            Local $m2 = _TsNormalizeMac(String($oCfg.MACAddress))");
            sb.AppendLine("            If $m2 <> \"\" And Not _TsMacListContains($macPipeList, $m2) Then");
            sb.AppendLine("                If $macPipeList <> \"\" Then $macPipeList &= \"|\"");
            sb.AppendLine("                $macPipeList &= $m2");
            sb.AppendLine("            EndIf");
            sb.AppendLine("        Next");
            sb.AppendLine("    EndIf");
            sb.AppendLine();
            sb.AppendLine("    Local $colProd = $oWMI.ExecQuery(\"SELECT UUID FROM Win32_ComputerSystemProduct\")");
            sb.AppendLine("    If IsObj($colProd) Then");
            sb.AppendLine("        For $oProd In $colProd");
            sb.AppendLine("            Local $u = StringUpper(StringStripWS(String($oProd.UUID), 3))");
            sb.AppendLine("            If $u <> \"\" And $u <> \"FFFFFFFF-FFFF-FFFF-FFFF-FFFFFFFFFFFF\" And $u <> \"00000000-0000-0000-0000-000000000000\" Then");
            sb.AppendLine("                $uuid = $u");
            sb.AppendLine("                ExitLoop");
            sb.AppendLine("            EndIf");
            sb.AppendLine("        Next");
            sb.AppendLine("    EndIf");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // Device matching: Priority 1 MAC, Priority 2 SMBIOS UUID, Priority 3 Hostname
            sb.AppendLine("Func _TsMatchDevice($hostName, $macPipeList, $uuid)");
            sb.AppendLine("    Local $sHostUpper = StringUpper(StringStripWS($hostName, 3))");
            sb.AppendLine("    Local $sUuidUpper = StringUpper(StringStripWS($uuid, 3))");
            sb.AppendLine();
            sb.AppendLine("    ; Priority 1: MAC Address(es)");
            for (int r = 0; r < enabledRows.Count; r++)
            {
                string macVal = enabledRows[r].GetValue("mac").Trim();
                if (!string.IsNullOrEmpty(macVal))
                {
                    sb.AppendLine(string.Format("    If _TsRowMatchesMac(\"{0}\", $macPipeList) Then Return {1}", EscapeAu3(macVal), r));
                }
            }
            sb.AppendLine();
            sb.AppendLine("    ; Priority 2: SMBIOS UUID");
            sb.AppendLine("    If $sUuidUpper <> \"\" Then");
            for (int r = 0; r < enabledRows.Count; r++)
            {
                string uuidVal = enabledRows[r].GetValue("smbios_uuid").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(uuidVal))
                {
                    sb.AppendLine(string.Format("        If $sUuidUpper = \"{0}\" Then Return {1}", EscapeAu3(uuidVal), r));
                }
            }
            sb.AppendLine("    EndIf");
            sb.AppendLine();
            sb.AppendLine("    ; Priority 3: Hostname");
            sb.AppendLine("    If $sHostUpper <> \"\" Then");
            for (int r = 0; r < enabledRows.Count; r++)
            {
                string hostVal = enabledRows[r].GetValue("hostname").Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(hostVal))
                {
                    sb.AppendLine(string.Format("        If $sHostUpper = \"{0}\" Then Return {1}", EscapeAu3(hostVal), r));
                }
            }
            sb.AppendLine("    EndIf");
            sb.AppendLine();
            sb.AppendLine("    Return -1");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // Pure AutoIt parameter lookup
            sb.AppendLine("Func _TsGetParam($rowIdx, $colKey)");
            sb.AppendLine("    Local $k = StringLower($colKey)");
            sb.AppendLine("    Switch $rowIdx");
            for (int r = 0; r < enabledRows.Count; r++)
            {
                DeviceRow row = enabledRows[r];
                sb.AppendLine("        Case " + r);
                sb.AppendLine("            Switch $k");
                HashSet<string> emittedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int c = 0; c < columns.Count; c++)
                {
                    string key = columns[c].key;
                    if (string.IsNullOrEmpty(key) || emittedKeys.Contains(key))
                    {
                        continue;
                    }
                    emittedKeys.Add(key);
                    string val = row.GetValue(key);
                    sb.AppendLine(string.Format("                Case \"{0}\"", EscapeAu3(key.ToLowerInvariant())));
                    sb.AppendLine(string.Format("                    Return \"{0}\"", EscapeAu3(val)));
                }
                if (row.values != null)
                {
                    foreach (KeyValuePair<string, string> kv in row.values)
                    {
                        if (string.IsNullOrEmpty(kv.Key) || emittedKeys.Contains(kv.Key))
                        {
                            continue;
                        }
                        emittedKeys.Add(kv.Key);
                        sb.AppendLine(string.Format("                Case \"{0}\"", EscapeAu3(kv.Key.ToLowerInvariant())));
                        sb.AppendLine(string.Format("                    Return \"{0}\"", EscapeAu3(kv.Value ?? "")));
                    }
                }
                sb.AppendLine("            EndSwitch");
            }
            sb.AppendLine("    EndSwitch");
            sb.AppendLine("    Return \"\"");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // Template replacement for launch targets
            sb.AppendLine("Func _TsResolveTemplate($rowIdx, $text)");
            sb.AppendLine("    Local $out = $text");
            for (int c = 0; c < columns.Count; c++)
            {
                string key = columns[c].key;
                if (string.IsNullOrEmpty(key))
                {
                    continue;
                }
                sb.AppendLine(string.Format("    $out = StringReplace($out, \"{{{0}}}\", _TsGetEffectiveParam($rowIdx, \"{0}\"), 0, 0)", EscapeAu3(key)));
            }
            sb.AppendLine("    Return $out");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // Launch helper
            sb.AppendLine("Func _TsLaunch($target)");
            sb.AppendLine("    If $target = \"\" Then Return");
            sb.AppendLine("    _TsLog(\"Launch: \" & $target)");
            sb.AppendLine("    If StringInStr($target, \"://\") > 0 Then");
            sb.AppendLine("        Local $sExpCmd = @WindowsDir & \"\\explorer.exe \" & '\"' & $target & '\"'");
            sb.AppendLine("        Local $iPid = Run($sExpCmd, @WindowsDir)");
            sb.AppendLine("        If $iPid = 0 Then ShellExecute($target, \"\", @WindowsDir)");
            sb.AppendLine("    Else");
            sb.AppendLine("        ShellExecute($target, \"\", @WindowsDir)");
            sb.AppendLine("    EndIf");
            sb.AppendLine("EndFunc");
            sb.AppendLine();

            // Main procedure
            sb.AppendLine("Func _TsMain()");
            sb.AppendLine("    _TsParseArgs()");
            sb.AppendLine("    _TsLog(\"=== START \" & $TS_GAME_NAME & \" (\" & $TS_GAME_SLUG & \") ===\")");
            sb.AppendLine("    _TsLog(\"Emergency abort hotkey: \" & $g_sAbortHotkey)");
            sb.AppendLine("    _TsLog(\"CLI args -> game=\" & $g_sArgGame & \" account=\" & $g_sArgAccount & \" timings=\" & $g_sArgTimings & \" tuner=\" & $g_iTuner & \"%\")");
            sb.AppendLine();
            sb.AppendLine("    Local $sHost = \"\", $sMacs = \"\", $sUuid = \"\"");
            sb.AppendLine("    _TsGetHostIdentity($sHost, $sMacs, $sUuid)");
            sb.AppendLine("    _TsLog(\"Host: \" & $sHost)");
            sb.AppendLine("    _TsLog(\"MACs: \" & _TsFormatMacs($sMacs))");
            sb.AppendLine("    _TsLog(\"UUID: \" & $sUuid)");
            sb.AppendLine();
            sb.AppendLine("    Local $iRow = _TsMatchDevice($sHost, $sMacs, $sUuid)");
            sb.AppendLine("    If $iRow < 0 Then");
            sb.AppendLine("        _TsLog(\"ERROR: PC not registered in embedded device table.\")");
            sb.AppendLine("        BlockInput(0)");
            sb.AppendLine("        Local $sInfo = \"Hostname: \" & $sHost & @CRLF & \"MACs: \" & _TsFormatMacs($sMacs) & @CRLF & \"SMBIOS UUID: \" & $sUuid");
            sb.AppendLine("        Local $iAns = MsgBox(16 + 4, \"TS - PC Not Registered (\" & $TS_GAME_NAME & \")\", \"This PC is not registered for \" & $TS_GAME_NAME & \".\" & @CRLF & @CRLF & $sInfo & @CRLF & @CRLF & \"Copy this PC identity to clipboard?\")");
            sb.AppendLine("        If $iAns = 6 Then ClipPut($sInfo)");
            sb.AppendLine("        Exit 2");
            sb.AppendLine("    EndIf");
            sb.AppendLine();
            sb.AppendLine("    _TsLog(\"Matched device row index: \" & $iRow)");
            sb.AppendLine("    If $g_sArgAccount <> \"\" Then");
            sb.AppendLine("        $g_iAccountRow = _TsMatchAccount($g_sArgAccount)");
            sb.AppendLine("        _TsLog(\"Account override '\" & $g_sArgAccount & \"' -> row \" & $g_iAccountRow)");
            sb.AppendLine("    EndIf");
            if (isDebug)
            {
                for (int c = 0; c < columns.Count; c++)
                {
                    string key = columns[c].key;
                    if (string.IsNullOrEmpty(key))
                    {
                        continue;
                    }
                    sb.AppendLine(string.Format("    _TsLog(\"Param {0} = \" & _TsGetParam($iRow, \"{0}\"))", EscapeAu3(key)));
                }
            }
            sb.AppendLine();

            // Pre-flight: closeProcesses
            if (!string.IsNullOrEmpty(preflight.closeProcesses))
            {
                string[] procs = preflight.closeProcesses.Split(new char[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
                for (int i = 0; i < procs.Length; i++)
                {
                    string p = procs[i].Trim();
                    if (!string.IsNullOrEmpty(p))
                    {
                        sb.AppendLine(string.Format("    _TsLog(\"Pre-flight ProcessClose: {0}\")", EscapeAu3(p)));
                        sb.AppendLine(string.Format("    ProcessClose(\"{0}\")", EscapeAu3(p)));
                    }
                }
            }

            // Pre-flight: skipLoginIfProcessRunning
            if (!string.IsNullOrEmpty(preflight.skipLoginIfProcessRunning))
            {
                string procName = preflight.skipLoginIfProcessRunning.Trim();
                string skipLaunch = "";
                if (!string.IsNullOrEmpty(preflight.skipLoginLaunchTarget))
                {
                    skipLaunch = preflight.skipLoginLaunchTarget.Trim();
                }
                else if (launches.Count > 0)
                {
                    skipLaunch = launches[launches.Count - 1];
                }

                sb.AppendLine(string.Format("    If ProcessExists(\"{0}\") Then", EscapeAu3(procName)));
                sb.AppendLine(string.Format("        _TsLog(\"Pre-flight skip login: process running ({0})\")", EscapeAu3(procName)));
                if (!string.IsNullOrEmpty(skipLaunch))
                {
                    sb.AppendLine(string.Format("        _TsLaunch(_TsResolveTemplate($iRow, \"{0}\"))", EscapeAu3(skipLaunch)));
                }
                sb.AppendLine("        Exit 0");
                sb.AppendLine("    EndIf");
            }

            // Pre-flight: blockInputDuringRun
            if (preflight.blockInputDuringRun)
            {
                sb.AppendLine("    If Not $g_bNoBlock Then");
                sb.AppendLine("        _TsLog(\"Enabling BlockInput(1)\")");
                sb.AppendLine("        BlockInput(1)");
                sb.AppendLine("    Else");
                sb.AppendLine("        _TsLog(\"Skipping BlockInput(1) due to -noblock\")");
                sb.AppendLine("    EndIf");
            }

            // Initial launches (if no explicit launch step exists)
            if (launches.Count > 0 && !hasLaunchStep)
            {
                sb.AppendLine();
                sb.AppendLine("    ; Initial launch targets");
                for (int i = 0; i < launches.Count; i++)
                {
                    if (!string.IsNullOrEmpty(launches[i]))
                    {
                        sb.AppendLine(string.Format("    _TsLaunch(_TsResolveTemplate($iRow, \"{0}\"))", EscapeAu3(launches[i])));
                    }
                }
            }

            // Steps
            sb.AppendLine();
            sb.AppendLine("    ; Recorded procedure steps");
            for (int i = 0; i < steps.Count; i++)
            {
                TsStep step = steps[i];
                if (step == null)
                {
                    continue;
                }
                string stepType = (step.type ?? "").Trim().ToLowerInvariant();
                sb.AppendLine(string.Format("    ; Step #{0}: {1}", i, EscapeNoteForComment(step.Describe() + (string.IsNullOrEmpty(step.note) ? "" : " | " + step.note))));

                if (step.deltaMs > 0)
                {
                    sb.AppendLine(string.Format("    _TsLog(\"Step #{0} delta wait: {1}ms\")", i, step.deltaMs));
                    sb.AppendLine(string.Format("    _TsSleep({0})", step.deltaMs));
                }

                if (stepType == "launch")
                {
                    sb.AppendLine("    Local $sGameUri" + i + " = _TsResolveGameUri($g_sArgGame)");
                    sb.AppendLine("    If $sGameUri" + i + " <> \"\" Then");
                    sb.AppendLine(string.Format("        _TsLaunch(_TsResolveTemplate($iRow, $sGameUri{0}))", i));
                    sb.AppendLine("    Else");
                    sb.AppendLine(string.Format("        _TsLaunch(_TsResolveTemplate($iRow, \"{0}\"))", EscapeAu3(step.launchTarget ?? "")));
                    sb.AppendLine("    EndIf");
                }
                else if (stepType == "win_wait_activate")
                {
                    string title = step.windowTitle ?? "";
                    int waitSec = (int)Math.Ceiling(Math.Max(1000, step.waitTimeoutMs) / 1000.0);
                    sb.AppendLine(string.Format("    _TsLog(\"Step #{0} WinWait: {1} (timeout {2}s)\")", i, EscapeAu3(title), waitSec));
                    sb.AppendLine(string.Format("    WinWait(\"{0}\", \"\", {1})", EscapeAu3(title), waitSec));
                    sb.AppendLine(string.Format("    WinActivate(\"{0}\")", EscapeAu3(title)));
                    sb.AppendLine(string.Format("    WinWaitActive(\"{0}\", \"\", 5)", EscapeAu3(title)));
                    if (step.maximizeWindow)
                    {
                        sb.AppendLine(string.Format("    WinSetState(\"{0}\", \"\", @SW_MAXIMIZE)", EscapeAu3(title)));
                    }
                }
                else if (stepType == "click")
                {
                    string btn = string.IsNullOrEmpty(step.button) ? "left" : step.button.ToLowerInvariant();
                    sb.AppendLine(string.Format("    _TsLog(\"Step #{0} MouseClick {1} ({2}, {3})\")", i, EscapeAu3(btn), step.x, step.y));
                    sb.AppendLine(string.Format("    MouseMove({0}, {1}, 2)", step.x, step.y));
                    sb.AppendLine(string.Format("    MouseClick(\"{0}\", {1}, {2}, 1, 0)", EscapeAu3(btn), step.x, step.y));
                }
                else if (stepType == "sleep")
                {
                    int fallbackMs = step.sleepMs > 0 ? step.sleepMs : 0;
                    if (!string.IsNullOrEmpty(step.sleepColumn))
                    {
                        string col = step.sleepColumn.Trim();
                        sb.AppendLine(string.Format("    Local $sWait{0} = _TsGetEffectiveParam($iRow, \"{1}\")", i, EscapeAu3(col)));
                        sb.AppendLine(string.Format("    Local $iWaitMs{0} = Number($sWait{0}) * 1000", i));
                        sb.AppendLine(string.Format("    If $iWaitMs{0} <= 0 Then $iWaitMs{0} = {1}", i, fallbackMs));
                        sb.AppendLine(string.Format("    _TsLog(\"Step #{0} sleep column {1}=\" & $sWait{0} & \" -> \" & $iWaitMs{0} & \"ms\")", i, EscapeAu3(col)));
                        sb.AppendLine(string.Format("    _TsSleep($iWaitMs{0})", i));
                    }
                    else
                    {
                        sb.AppendLine(string.Format("    _TsLog(\"Step #{0} sleep {1}ms\")", i, fallbackMs));
                        sb.AppendLine(string.Format("    _TsSleep({0})", fallbackMs));
                    }
                }
                else if (stepType == "placeholder")
                {
                    string col = !string.IsNullOrEmpty(step.mappedColumn)
                        ? step.mappedColumn.Trim()
                        : StripBraces(step.token);
                    sb.AppendLine(string.Format("    Local $sVal{0} = _TsGetEffectiveParam($iRow, \"{1}\")", i, EscapeAu3(col)));
                    sb.AppendLine(string.Format("    _TsLog(\"Step #{0} Send raw [{1}] = \" & $sVal{0})", i, EscapeAu3(col)));
                    sb.AppendLine(string.Format("    Send($sVal{0}, 1)", i));
                }
                else if (stepType == "keyevent")
                {
                    string keyExpr = string.IsNullOrEmpty(step.keyExpr) ? "{ENTER}" : step.keyExpr;
                    sb.AppendLine(string.Format("    _TsLog(\"Step #{0} Keyevent: {1}\")", i, EscapeAu3(keyExpr)));
                    sb.AppendLine(string.Format("    Send(\"{0}\", 0)", EscapeAu3(keyExpr)));
                }
            }

            sb.AppendLine();
            sb.AppendLine("    BlockInput(0)");
            sb.AppendLine("    _TsLog(\"=== END \" & $TS_GAME_NAME & \" ===\")");
            sb.AppendLine("EndFunc");

            return sb.ToString();
        }

        private static string StripBraces(string token)
        {
            if (string.IsNullOrEmpty(token))
            {
                return "";
            }
            return token.Trim().TrimStart('{').TrimEnd('}').Trim();
        }

        private static string EscapeNoteForComment(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return "";
            }
            return s.Replace("\r\n", " ").Replace("\n", " ").Replace("\r", " ");
        }
    }
}
