# fotografar.ps1 — tira os prints das 6 vistas de referência (seção 4.10 do plano) pelo terminal.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\fotografar.ps1
#
# Usa a cena de estresse (sempre igual e sem save). Os PNG (2340×1080, sem a interface) ficam em
# Capturas\AAAAMMDD-HHMMSS\ e uma cópia em Capturas\ultimas\ (a pasta Capturas fica fora do Git).
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = 6 prints · 1 = falhou · 3 = não deu para saber.

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Fotógrafo automático'
    $inicio = Get-Date
    Write-Host 'Abrindo o Unity 6.3 (sem janela, com placa de vídeo) para fotografar...'
    # Sem -quit: o fotógrafo entra no Play e fecha o Unity sozinho no fim (ou depois de 5 min).
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.TirarPeloTerminal')
    $r = Invoke-UnityBatch -NomeLog 'fotografar.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    if (-not $msgs.LogEncontrado) { Write-Host 'Não deu para saber: o Unity não gerou o log.' -ForegroundColor Red; exit 3 }
    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($r.Codigo -ne 0 -and $dica) { Write-Host "Não deu para saber: $dica" -ForegroundColor Red; exit 3 }
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $msgs.Linhas | Where-Object { $_.StartsWith('[ExecutorNoPlay]') -or $_.StartsWith('[FotografoVistas]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }

    $ultimas = Join-Path $Raiz 'Capturas\ultimas'
    $prints = @(Get-ChildItem $ultimas -Filter '*.png' -ErrorAction SilentlyContinue | Where-Object { $_.LastWriteTime -ge $inicio.AddSeconds(-5) })
    Write-Host "Log completo: $($r.Log)" -ForegroundColor DarkGray
    if ($r.Codigo -eq 0 -and $prints.Count -eq 6) {
        $prints | ForEach-Object { Write-Host ("  {0} ({1:0} KB)" -f $_.FullName, ($_.Length / 1KB)) }
        Write-Host '6 prints prontos.' -ForegroundColor Green
        exit 0
    }
    Write-Host "Saíram $($prints.Count) de 6 prints." -ForegroundColor Red
    Write-FimDoLog $msgs.Linhas 20
    exit 1
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
