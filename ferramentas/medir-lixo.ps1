# medir-lixo.ps1 — mede o lixo de memória (GC) criado por quadro e mostra de quais scripts ele vem.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\medir-lixo.ps1
#
# Roda a cena de estresse no Play (dentro do Unity, sem janela). Meta do plano: 0 KB por quadro.
# Relatório em Jogo\Logs\lixo-por-quadro.txt. Leva uns 2 minutos.
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = mediu · 1 = falhou · 3 = não deu para saber.

# medir-lixo.ps1 -Combate: mede com o jogador atacando sem parar (lança e arco no tubarão) — prova do M2-01.
# medir-lixo.ps1 -Telas: mede usando a Mochila, o Fabricar e o baú sem parar — prova do FIX-04.
# medir-lixo.ps1 -Pilhas (junto com os outros): mostra também a função que criou cada lixo.
# medir-lixo.ps1 -Construindo: mede com o modo construção em uso (trocar, girar, colocar e tirar) — prova da V1-02.
param([switch]$Combate, [switch]$Telas, [switch]$Construindo, [switch]$Pilhas)

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Lixo de memória por quadro'
    $relatorio = Join-Path $PastaLogs 'lixo-por-quadro.txt'
    if (Test-Path $relatorio) { Remove-Item $relatorio -Force }
    Write-Host 'Abrindo o Unity 6.3 para medir (uns 2 minutos)...'
    $argumentos = @('-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.MedidorLixoAutomatico.MedirPeloTerminal')
    $env:JOGO_LIXO_COMBATE = if ($Combate) { '1' } else { '' }
    $env:JOGO_LIXO_TELAS = if ($Telas) { '1' } else { '' }
    $env:JOGO_LIXO_CONSTRUINDO = if ($Construindo) { '1' } else { '' }
    $env:JOGO_LIXO_PILHAS = if ($Pilhas) { '1' } else { '' }
    $r = Invoke-UnityBatch -NomeLog 'medir-lixo.log' -Argumentos $argumentos -ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($r.Codigo -ne 0 -and $dica) { Write-Host "Não deu para saber: $dica" -ForegroundColor Red; exit 3 }
    Write-Mensagens $msgs.Erros 'ERRO' Red

    if ($r.Codigo -eq 0 -and (Test-Path $relatorio)) {
        Get-Content $relatorio -Encoding UTF8 | ForEach-Object { Write-Host "  $_" }
        Write-Host "Relatório: $relatorio" -ForegroundColor DarkGray
        exit 0
    }
    $msgs.Linhas | Where-Object { $_.StartsWith('[ExecutorNoPlay]') } | Select-Object -Unique | ForEach-Object { Write-Host "  $_" }
    Write-Host 'A medição não terminou.' -ForegroundColor Red
    Write-FimDoLog $msgs.Linhas 20
    exit 1
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
