param([string]$Action = 'arbre', [string]$Nom = '', [string]$Texte = '')
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$A = [System.Windows.Automation.AutomationElement]
$C = [System.Windows.Automation.TreeScope]
$p = Get-Process CalculLibre -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 } | Select-Object -First 1
if (-not $p) { 'CalculLibre non lancé'; exit 1 }
$fen = $A::FromHandle($p.MainWindowHandle)
$tous = $fen.FindAll($C::Descendants, [System.Windows.Automation.Condition]::TrueCondition)
function Trouver([string]$n) { foreach ($e in $tous) { try { if ($e.Current.Name -like $n -and $e.Current.ControlType.ProgrammaticName -match "Button|ListItem|TabItem|MenuItem") { return $e } } catch {} }; foreach ($e in $tous) { try { if ($e.Current.Name -like $n) { return $e } } catch {} }; return $null }
switch ($Action) {
  'arbre' {
    $l = foreach ($e in $tous) { try { $c = $e.Current; if ($c.Name -or $c.ControlType.ProgrammaticName -match 'Edit|Button|ComboBox|List') { "{0,-28} | {1} | {2}" -f $c.ControlType.ProgrammaticName, $c.Name.Substring(0,[Math]::Min(80,$c.Name.Length)), $c.AutomationId } } catch {} }
    $l | Select-Object -First 400
  }
  'clic' {
    $e = Trouver $Nom; if (-not $e) { "introuvable : $Nom"; exit 1 }
    try { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); "invoqué : $($e.Current.Name)" }
    catch { try { $e.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select(); "sélectionné : $($e.Current.Name)" } catch { try { $e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand(); "déplié : $($e.Current.Name)" } catch { "pas d'action : $($_.Exception.Message)" } } }
  }
  'compter' { ($tous | Where-Object { try { $_.Current.Name -like $Nom } catch { $false } }).Count }
}
