# provar-construcao.ps1 — prova da V1-02: casa 12x12x3, escadas, paredes, porta, teto, lixo e queda em cascata.
#
# Como usar (na pasta C:\RAFT-MOBILE, Unity Hub aberto e o editor fechado):
#   powershell -ExecutionPolicy Bypass -File ferramentas\provar-construcao.ps1
#
# Relatório: Jogo\Logs\prova-construcao.txt. Fotos: Capturas\construcao.
# Código de saída: 0 = tudo provado · 1 = alguma etapa falhou · 3 = problema no script.

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Prova da construção 3D (V1-02)'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.FotografoAutomatico.ProvarConstrucao')
    $r = Invoke-UnityBatch -NomeLog 'provar-construcao.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."
    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    Write-Mensagens $msgs.Erros 'ERRO' Red
    $relatorio = Join-Path $Raiz 'Jogo\Logs\prova-construcao.txt'
    if (Test-Path $relatorio) { Get-Content $relatorio -Encoding UTF8 | ForEach-Object { Write-Host "  $_" } }
    if ($r.Codigo -ne 0) { Write-Host 'A prova não passou.' -ForegroundColor Red; Write-FimDoLog $msgs.Linhas 25; exit 1 }
    Write-Host 'Prova da construção: tudo certo.' -ForegroundColor Green
    exit 0
} catch {
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
