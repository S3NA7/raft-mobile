# revisar-antigravity.ps1 — pede uma revisão (ou outra tarefa só de leitura) ao Antigravity pelo terminal.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\revisar-antigravity.ps1 -Arquivo pedido.txt
#   ... -Modelo gemini-4-neon-high      (padrão; "agy models" lista os modelos)
#   ... -Escrever                       deixa o Antigravity editar arquivos (modo accept-edits)
#
# O pedido vai num arquivo de texto (UTF-8) e entra pela entrada padrão: assim aspas e acentos chegam
# certos (o PowerShell 5.1 estraga aspas duplas passadas como argumento para programas).
# Por padrão roda no modo "plan" (só lê). Lembre no pedido: não abrir o Unity nem rodar adb se o celular
# estiver medindo, e responder em português.
# Código de saída: o do Antigravity (0 = respondeu).

#   ... -ComDiff                        junta ao pedido o "git diff" e os arquivos novos ainda fora do Git
#                                       (no modo sem janela o Antigravity não pode rodar comandos, só ler arquivos)

param(
    [Parameter(Mandatory)][string]$Arquivo,
    [string]$Modelo = 'gemini-4-neon-high',
    [int]$MinutosLimite = 15,
    [switch]$Escrever,
    [switch]$ComDiff
)

. (Join-Path $PSScriptRoot '_comum.ps1')

$agy = Join-Path $env:LOCALAPPDATA 'agy\bin\agy.exe'
if (-not (Test-Path $agy)) {
    $comando = Get-Command agy -ErrorAction SilentlyContinue
    if ($comando) { $agy = $comando.Source }
    else { Write-Host 'Não achei o Antigravity (agy.exe). Ele está instalado neste PC?' -ForegroundColor Red; exit 3 }
}
if (-not (Test-Path $Arquivo)) { Write-Host "Não achei o arquivo do pedido: $Arquivo" -ForegroundColor Red; exit 3 }

$utf8 = New-Object Text.UTF8Encoding $false
$OutputEncoding = $utf8
try { [Console]::OutputEncoding = $utf8 } catch {} # sem console (saída redirecionada)
$caminhoPedido = (Resolve-Path $Arquivo).Path
$pedido = [IO.File]::ReadAllText($caminhoPedido, [Text.Encoding]::UTF8)
$modo = if ($Escrever) { 'accept-edits' } else { 'plan' }

Set-Location $Raiz
if ($ComDiff) {
    $git = New-Object System.Text.StringBuilder
    [void]$git.AppendLine("`n`n===== git diff (mudanças ainda não commitadas) =====")
    [void]$git.AppendLine((& git -c core.quotepath=off diff | Out-String))
    foreach ($novo in @(& git -c core.quotepath=off ls-files --others --exclude-standard)) {
        $caminhoNovo = [IO.Path]::GetFullPath((Join-Path $Raiz $novo))
        if ($caminhoNovo -eq [IO.Path]::GetFullPath($caminhoPedido)) { continue } # o próprio pedido
        if ($novo -match '\.(cs|ps1|shader|hlsl|md|json|txt|asmdef)$') {
            [void]$git.AppendLine("===== arquivo novo: $novo =====")
            [void]$git.AppendLine([IO.File]::ReadAllText((Join-Path $Raiz $novo), [Text.Encoding]::UTF8))
        }
    }
    $pedido += "`n`nNÃO rode comandos (não há permissão): o diff está abaixo; leia outros arquivos do projeto se precisar." + $git.ToString()
}
$pedido | & $agy --model $Modelo --mode $modo --print-timeout "$($MinutosLimite * 60)s"
exit $LASTEXITCODE
