# gerar-apk.ps1 — gera o APK de teste do Android (IL2CPP, ARM64) em C:\RAFT-MOBILE\Builds\jogo-teste.apk.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1
#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -Desenvolvimento   (conecta no Profiler)
#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -Comparacao vulkan  (ou gles3)
#       APK de comparação de API gráfica: só aquela API, sem limite de 60 fps, em Builds\jogo-comparacao-<api>.apk
#
# Precisa: editor do Unity FECHADO e Unity Hub ABERTO (licença).
# Código de saída: 0 = APK gerado · 1 = o build falhou · 3 = não deu para saber.

#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -Prototipo  protótipo E1c (estresse + ilha aditiva de teste,
#       símbolo PROTOTIPO_E1C), em Builds\jogo-prototipo.apk
#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -Estresse   só a cena de estresse (C0-07),
#       em Builds\jogo-estresse.apk (com -Comparacao: Builds\jogo-estresse-<api>.apk)
#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -EstresseIlha caverna   estresse + a ilha temática
#       carregada e o jogador dentro dela (E8+: "a cena de estresse da caverna está dentro do orçamento"),
#       em Builds\jogo-estresse-caverna.apk
#   powershell -ExecutionPolicy Bypass -File ferramentas\gerar-apk.ps1 -EstresseNavio 2   (ou 1)
#       combate contínuo na cena de estresse, em Builds\jogo-estresse-navio-t2.apk

param(
    [switch]$Desenvolvimento,
    [ValidateSet('vulkan', 'gles3')][string]$Comparacao,
    [switch]$Estresse,
    [switch]$Prototipo,
    [string]$EstresseIlha = '',
    [ValidateSet(1, 2)][int]$EstresseNavio,
    [switch]$EstresseCasa   # V1-02: casa 12x12x3 na cena de estresse; com -EstresseNavio, o navio também vem
)

. (Join-Path $PSScriptRoot '_comum.ps1')

function Stop-Resultado([int]$codigo, [string]$texto, [ConsoleColor]$cor) {
    Write-Host ''
    Write-Host $texto -ForegroundColor $cor
    exit $codigo
}

try {
    if ($EstresseNavio -and ($Prototipo -or $EstresseIlha)) {
        Stop-Resultado 1 'Use -EstresseNavio separado de -Prototipo e -EstresseIlha.' Red
    }
    Write-Titulo 'Gerar APK de teste'
    # O ConstrutorBuild gera num arquivo temporário e só troca este APK no fim, se deu certo.
    # Mesmo nome que o ConstrutorBuild.cs usa.
    $nomeApk = if ($Prototipo) { 'jogo-prototipo' } elseif ($EstresseIlha) { "jogo-estresse-$EstresseIlha" } elseif ($Estresse) { 'jogo-estresse' } elseif ($Comparacao) { 'jogo-comparacao' } else { 'jogo-teste' }
    if ($EstresseNavio) { $nomeApk = "jogo-estresse-navio-t$EstresseNavio" }
    if ($EstresseCasa) { $nomeApk = if ($EstresseNavio) { "$nomeApk-casa" } else { 'jogo-estresse-casa' } }
    if ($Comparacao) { $nomeApk += "-$Comparacao" }
    $apk = Join-Path $Raiz "Builds\$nomeApk.apk"

    $argumentos = @('-quit', '-buildTarget', 'Android', '-executeMethod', 'Jogo.Ferramentas.ConstrutorBuild.GerarApkTeste')
    if ($Desenvolvimento) { $argumentos += '-desenvolvimento' }
    if ($Comparacao) { $argumentos += @('-comparacaoApi', $Comparacao) }
    if ($Estresse) { $argumentos += '-cenaEstresse' }
    if ($Prototipo) { $argumentos += '-prototipoE1c' }
    if ($EstresseIlha) { $argumentos += @('-cenaEstresse', '-estresseIlha', $EstresseIlha) }
    if ($EstresseNavio) { $argumentos += @('-cenaEstresse', '-estresseNavio', "$EstresseNavio") }
    if ($EstresseCasa) { $argumentos += @('-cenaEstresse', '-estresseCasa') }
    Write-Host 'Abrindo o Unity 6.3 sem janela para gerar o APK (o primeiro pode levar de 10 a 20 minutos)...'
    $r = Invoke-UnityBatch -NomeLog 'gerar-apk.log' -Argumentos $argumentos -ComGraficos
    Write-Host ("O Unity terminou em {0} min {1} s (código {2})." -f [int][Math]::Floor($r.Segundos / 60), ($r.Segundos % 60), $r.Codigo)

    $msgs = Read-MensagensCompilacao -CaminhoLog $r.Log
    if (-not $msgs.LogEncontrado) { Stop-Resultado 3 'Não deu para saber: o Unity não gerou o log.' Red }

    $dica = Get-DicaFalhaUnity $r.Codigo $msgs.Linhas
    if ($r.Codigo -ne 0 -and $dica) { Stop-Resultado 3 "Não deu para saber: $dica" Red }

    # Resumo escrito pelo ConstrutorBuild.cs
    $resumo = $msgs.Linhas | Where-Object { $_.Contains('[ConstrutorBuild] Resultado:') } | Select-Object -Last 1
    $errosBuild = @($msgs.Linhas | Where-Object { $_.Contains('[ConstrutorBuild] ERRO:') } | ForEach-Object { $_.Trim() } | Select-Object -Unique)

    # Falhas do Gradle (a etapa que monta o APK no fim): o bloco "What went wrong" vai até "* Try:".
    $gradle = New-Object System.Collections.Generic.List[string]
    $inicioGradle = -1
    for ($i = 0; $i -lt $msgs.Linhas.Length; $i++) {
        if ($msgs.Linhas[$i] -match '\* What went wrong:') { $inicioGradle = $i; break }
        if ($inicioGradle -lt 0 -and $msgs.Linhas[$i] -match 'FAILURE: Build failed') { $inicioGradle = $i }
    }
    if ($inicioGradle -ge 0) {
        $fim = [Math]::Min($msgs.Linhas.Length - 1, $inicioGradle + 40)
        for ($j = $inicioGradle; $j -le $fim; $j++) {
            if ($j -gt $inicioGradle -and $msgs.Linhas[$j] -match '^\* Try:') { break }
            $gradle.Add($msgs.Linhas[$j].TrimEnd())
        }
    }

    Write-Mensagens $msgs.Erros 'ERRO' Red
    Write-Mensagens $msgs.Avisos 'AVISO' Yellow
    foreach ($e in $errosBuild) { Write-Host "  [ERRO NO BUILD] $($e.Replace('[ConstrutorBuild] ERRO: ', ''))" -ForegroundColor Red }
    if ($gradle.Count -gt 0) {
        Write-Host '  [ERRO NO GRADLE] (montagem final do APK):' -ForegroundColor Red
        $gradle | ForEach-Object { Write-Host "      $_" }
    }

    Write-Titulo 'Resultado'
    if ($resumo) { Write-Host ($resumo.Trim().Replace('[ConstrutorBuild] ', '')) }
    Write-Host "Log completo: $($r.Log)" -ForegroundColor DarkGray

    # O "Resultado: Succeeded" só é escrito se o temporário foi gerado, conferido e movido (ver ConstrutorBuild.cs).
    $apkNovo = (Test-Path $apk) -and ((Get-Item $apk).Length -gt 0)
    $deuCerto = $r.Codigo -eq 0 -and $resumo -and $resumo.Contains('Resultado: Succeeded') -and $apkNovo
    if ($deuCerto) {
        $mb = [Math]::Round((Get-Item $apk).Length / 1MB, 1)
        if ($msgs.Avisos.Count -gt 0) { Write-Host "Atenção: $($msgs.Avisos.Count) aviso(s) no nosso código (rode ferramentas\compilar.ps1)." -ForegroundColor Yellow }
        Stop-Resultado 0 "APK gerado: $apk ($mb MB)" Green
    }
    if ($msgs.Erros.Count -gt 0 -or $errosBuild.Count -gt 0 -or $gradle.Count -gt 0) {
        Stop-Resultado 1 'O build FALHOU. Os erros estão acima.' Red
    }
    Write-Host 'Últimas linhas do log:' -ForegroundColor DarkGray
    Write-FimDoLog $msgs.Linhas 30
    Stop-Resultado 3 'Não deu para saber: o build não terminou com sucesso, mas nenhum erro foi reconhecido.' Red
} catch {
    Write-Host ''
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
