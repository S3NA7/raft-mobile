# fotografar.ps1 — tira os prints das 9 vistas de referência (seção 4.10 do plano e P0-02) pelo terminal.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\fotografar.ps1
#
# Usa a cena de estresse (sempre igual e sem save). Os PNG (2340×1080) ficam em Capturas\AAAAMMDD-HHMMSS\
# e uma cópia em Capturas\ultimas\ (a pasta Capturas fica fora do Git). As vistas 01 a 06 são só o mundo;
# 07 a 09 têm a interface (em jogo, mochila aberta e construção com o fantasma).
# No fim, monta as comparações "antes | depois" em Capturas\comparar\ (comparar-prints.ps1).
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = 9 prints · 1 = falhou · 3 = não deu para saber.

# Uso: fotografar.ps1 (20:9, compara com o "antes") · fotografar.ps1 -Largura 1920 (16:9) ou 2520 (21:9):
#      só tira os prints nessa largura, em Capturas\ultimas-<largura>, sem comparar (P6-08).
# fotografar.ps1 -Perfil Baixo: fixa o perfil de qualidade e guarda os prints em Capturas\ultimas-Baixo, sem comparar.
param([int]$Largura = 0, [ValidateSet('', 'Baixo', 'Medio', 'Alto')][string]$Perfil = '')

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Fotógrafo automático'
    $inicio = Get-Date
    Write-Host 'Abrindo o Unity 6.3 (sem janela, com placa de vídeo) para fotografar...'
    # Sem -quit: o fotógrafo entra no Play e fecha o Unity sozinho no fim (ou depois de 5 min).
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.TirarPeloTerminal')
    if ($Largura -gt 0 -and $Largura -ne 2340) { $argumentos += @('-larguraFoto', "$Largura") }
    $env:JOGO_PERFIL_FOTO = $Perfil
    $r = Invoke-UnityBatch -NomeLog 'fotografar.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    if (-not $msgs.LogEncontrado) { Write-Host 'Não deu para saber: o Unity não gerou o log.' -ForegroundColor Red; exit 3 }
    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($r.Codigo -ne 0 -and $dica) { Write-Host "Não deu para saber: $dica" -ForegroundColor Red; exit 3 }
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[ExecutorNoPlay]') -or $_.StartsWith('[FotografoVistas]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }

    $outraLargura = $Largura -gt 0 -and $Largura -ne 2340
    $ultimas = if ($outraLargura) { Join-Path $Raiz "Capturas\ultimas-$Largura" } else { Join-Path $Raiz 'Capturas\ultimas' }
    $prints = @(Get-ChildItem $ultimas -Filter '*.png' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $inicio.AddSeconds(-5) })
    Write-Host "Log completo: $($r.Log)" -ForegroundColor DarkGray
    $esperados = 15
    if ($r.Codigo -eq 0 -and $prints.Count -eq $esperados) {
        $prints | ForEach-Object { Write-Host ("  {0} ({1:0} KB)" -f $_.FullName, ($_.Length / 1KB)) }
        Write-Host "$esperados prints prontos." -ForegroundColor Green
        if ($outraLargura) { exit 0 }
        if ($Perfil -and $Perfil -ne 'Alto') {
            $destino = Join-Path $Raiz "Capturas\ultimas-$Perfil"
            New-Item -ItemType Directory -Force $destino | Out-Null
            $prints | ForEach-Object { Copy-Item $_.FullName (Join-Path $destino $_.Name) -Force }
            Write-Host "Cópia do perfil $Perfil em $destino (sem comparar)." -ForegroundColor Green
            exit 0
        }
        & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'comparar-prints.ps1') | Out-Host
        if ($LASTEXITCODE -ne 0) { Write-Host 'Os prints saíram, mas as comparações não.' -ForegroundColor Red; exit 1 }
        exit 0
    }
    Write-Host "Saíram $($prints.Count) de $esperados prints." -ForegroundColor Red
    Write-FimDoLog $msgs.Linhas 20
    exit 1
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
