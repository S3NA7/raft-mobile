# rodar-no-unity.ps1 — roda uma função de editor do projeto pelo terminal (Unity em batchmode).
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\rodar-no-unity.ps1 -Metodo Jogo.Ferramentas.ConfigurarQualidade.Configurar
#   ... -ComGraficos     liga a placa de vídeo (necessário para tirar prints, por exemplo)
#
# Mostra os erros de compilação, as exceções e as linhas "[Marca] ..." que a função escrever.
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = rodou sem erro · 1 = erro · 3 = não deu para saber.

param(
    [Parameter(Mandatory)][string]$Metodo,
    [switch]$ComGraficos
)

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo "Rodar no Unity: $Metodo"
    $nomeLog = 'rodar-' + ($Metodo.Split('.')[-2]) + '.log'
    $r = Invoke-UnityBatch -NomeLog $nomeLog -Argumentos @('-quit', '-buildTarget', 'Android', '-executeMethod', $Metodo) -ComGraficos:$ComGraficos
    Write-Host "O Unity terminou em $($r.Segundos) s (código $($r.Codigo))."

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    if (-not $msgs.LogEncontrado) { Write-Host 'Não deu para saber: o Unity não gerou o log.' -ForegroundColor Red; exit 3 }
    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($r.Codigo -ne 0 -and $dica) { Write-Host "Não deu para saber: $dica" -ForegroundColor Red; exit 3 }

    Write-Mensagens $msgs.Erros 'ERRO' Red
    Write-Mensagens $msgs.Avisos 'AVISO' Yellow

    # Linhas que a função escreveu ("[NomeDaClasse] texto", convenção do projeto) e exceções.
    $classe = $Metodo.Split('.')[-2]
    $relatorio = @($msgs.Linhas | Where-Object { $_.StartsWith("[$classe] ") } | Select-Object -Unique)
    $excecoes = New-Object System.Collections.Generic.List[string]
    $msgs.Linhas | Where-Object { $_ -match 'Exception:|executeMethod.*(failed|could not be found)|Couldn''t call method' } |
        Select-Object -Unique | ForEach-Object { $excecoes.Add($_) }
    # Debug.LogError/LogException da própria função: no log, a mensagem vem antes das linhas
    # "UnityEngine.DebugLogHandler...", "UnityEngine.Logger..." e "UnityEngine.Debug:LogError".
    for ($i = 1; $i -lt $msgs.Linhas.Length; $i++) {
        if ($msgs.Linhas[$i] -match '^UnityEngine\.Debug:Log(Error|Exception)') {
            $j = $i - 1
            while ($j -gt 0 -and $msgs.Linhas[$j].StartsWith('UnityEngine.')) { $j-- }
            $mensagem = $msgs.Linhas[$j].Trim()
            if ($mensagem -and -not $excecoes.Contains($mensagem)) { $excecoes.Add($mensagem) }
        }
    }
    $relatorio | ForEach-Object { Write-Host "  $_" }
    $excecoes | ForEach-Object { Write-Host "  [EXCEÇÃO] $_" -ForegroundColor Red }
    Write-Host "Log completo: $($r.Log)" -ForegroundColor DarkGray

    if ($r.Codigo -eq 0 -and $msgs.Erros.Count -eq 0 -and $excecoes.Count -eq 0) {
        Write-Host 'Rodou sem erros.' -ForegroundColor Green
        exit 0
    }
    if ($msgs.Erros.Count -gt 0 -or $excecoes.Count -gt 0) { Write-Host 'Deu ERRO (veja acima).' -ForegroundColor Red; exit 1 }
    Write-Host 'Não deu para saber: o Unity fechou com falha sem erro reconhecido. Últimas linhas:' -ForegroundColor Red
    Write-FimDoLog $msgs.Linhas 25
    exit 3
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
