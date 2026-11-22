# teste-celular.ps1 — sessão completa de testes da camada 0 no celular, com um comando só.
#
# Como usar (na pasta C:\RAFT-MOBILE, celular conectado e desbloqueado, Unity Hub aberto):
#   powershell -ExecutionPolicy Bypass -File ferramentas\teste-celular.ps1
#   ... -GerarApks     gera os 4 APKs antes (normal, estresse, estresse Vulkan e OpenGL ES 3 sem limite)
#
# O que faz (uns 13 minutos; não precisa mexer no celular, só deixar a tela ligada):
#   1. instala o APK normal, confere o save (migração do save antigo) e mede 2 min;
#   2. instala a cena de estresse (60 fps, como o jogo) e mede 3 min;
#   3. compara Vulkan x OpenGL ES 3 na cena de estresse SEM limite de fps (2 min cada);
#   4. tira prints de cada etapa e volta o APK normal para o celular (sempre, mesmo se algo falhar).
# Resultado: Builds\teste-celular\AAAAMMDD-HHMMSS\ (resumo.txt, prints e logs).
# Código de saída: 0 = tudo certo · 1 = alguma etapa falhou · 2 = rodou, mas alguma medição ficou
# abaixo do aceitável · 3 = problema no script · 4 = falta o celular.

param([switch]$GerarApks)

. (Join-Path $PSScriptRoot '_comum.ps1')

$pastaFerramentas = $PSScriptRoot
$pasta = Join-Path $Raiz ("Builds\teste-celular\" + (Get-Date -Format 'yyyyMMdd-HHmmss'))
$resumo = New-Object System.Collections.Generic.List[string]
$falhas = 0
$abaixo = 0

function Rodar([string]$script, [string[]]$argumentos) {
    $saida = & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $pastaFerramentas $script) @argumentos 2>&1 | Out-String
    $codigo = $LASTEXITCODE
    Write-Host $saida
    return [pscustomobject]@{ Codigo = $codigo; Texto = $saida }
}

function Tirar-Print([string]$celular, [string]$nome) {
    $captura = Invoke-Adb @('-s', $celular, 'shell', 'screencap', '-p', '/sdcard/teste-c0.png')
    if ($captura.Codigo -ne 0) { $script:falhas++; $resumo.Add("  print $nome falhou: $($captura.Texto)"); return }
    $copia = Invoke-Adb @('-s', $celular, 'pull', '/sdcard/teste-c0.png', (Join-Path $pasta "$nome.png"))
    if ($copia.Codigo -ne 0) { $script:falhas++; $resumo.Add("  print $nome não veio para o PC: $($copia.Texto)") }
    Invoke-Adb @('-s', $celular, 'shell', 'rm', '/sdcard/teste-c0.png') | Out-Null
}

function Medir([string]$celular, [string]$rotulo, [string]$apk, [int]$minutos, [switch]$LerSave) {
    Write-Titulo "Etapa: $rotulo"
    $resumo.Add("== $rotulo ==")
    # Log limpo antes de abrir: a linha [Save] (e o resto) é desta etapa, não de antes.
    $limpou = Invoke-Adb @('-s', $celular, 'logcat', '-c')
    if ($limpou.Codigo -ne 0) { $script:falhas++; $resumo.Add("  não consegui limpar o log do celular: $($limpou.Texto)"); return }
    $instalar = Rodar 'instalar.ps1' @('-Apk', $apk, '-Serial', $celular)
    if ($instalar.Codigo -ne 0) { $script:falhas++; $resumo.Add("  a instalação falhou (código $($instalar.Codigo))"); return }
    Start-Sleep -Seconds 12 # o jogo abre e passa do carregamento
    Tirar-Print $celular "$rotulo-inicio"

    if ($LerSave) {
        # Antes da medição (ela limpa o log): como o save foi carregado (migração do save antigo).
        $log = Invoke-Adb @('-s', $celular, 'logcat', '-d', '-s', 'Unity:I') -SegundosLimite 60
        if ($log.Codigo -ne 0) { $script:falhas++; $resumo.Add("  save: não consegui ler o log ($($log.Texto))") }
        else {
            $linhasSave = @(($log.Texto -split "`r?`n") | Where-Object { $_ -match '\[Save\]' } | Select-Object -Last 3)
            if ($linhasSave.Count -gt 0) { $linhasSave | ForEach-Object { $resumo.Add('  ' + $_.Trim()) } }
            else { $script:falhas++; $resumo.Add('  save: nenhuma linha [Save] no log') }
        }
    }

    $inicioMedida = Get-Date
    $medida = Rodar 'desempenho.ps1' @('-Minutos', "$minutos", '-Serial', $celular)
    Tirar-Print $celular "$rotulo-fim"
    $linhas = ($medida.Texto -split "`r?`n") | Where-Object { $_ -match 'fps médio|Pior segundo|Pior quadro|1% pior|CPU:|Desenho por quadro|Memória|Aquecimento|Bateria|META|ACEITÁVEL|ABAIXO|limitado' }
    $linhas | ForEach-Object { $resumo.Add("  " + $_.Trim()) }
    switch ($medida.Codigo) {
        0 { }
        1 { $script:abaixo++; $resumo.Add('  resultado: ABAIXO DO ACEITÁVEL') }
        default { $script:falhas++; $resumo.Add("  a medição não deu resultado (código $($medida.Codigo))") }
    }
    # Só o log criado por ESTA medição.
    $log = Get-ChildItem (Join-Path $Raiz 'Builds\desempenho\sessao-*.log') -ErrorAction SilentlyContinue |
        Where-Object { $_.LastWriteTime -ge $inicioMedida } | Sort-Object LastWriteTime | Select-Object -Last 1
    if ($log) { Copy-Item $log.FullName (Join-Path $pasta "$rotulo.log") }
}

$celular = $null
$apkNormal = Join-Path $Raiz 'Builds\jogo-teste.apk'
$saida = 0
try {
    Write-Titulo 'Teste da camada 0 no celular'
    New-Item -ItemType Directory -Force $pasta | Out-Null
    $celular = Select-Celular ''
    if (-not $celular) { exit 4 }

    $apkEstresse = Join-Path $Raiz 'Builds\jogo-estresse.apk'
    $apkEstresseVulkan = Join-Path $Raiz 'Builds\jogo-estresse-vulkan.apk'
    $apkEstresseGles = Join-Path $Raiz 'Builds\jogo-estresse-gles3.apk'
    $faltaApk = @($apkNormal, $apkEstresse, $apkEstresseVulkan, $apkEstresseGles) | Where-Object { -not (Test-Path $_) }
    if ($GerarApks -or $faltaApk) {
        Write-Titulo 'Gerando os APKs'
        foreach ($argumentos in @(@(), @('-Estresse'), @('-Estresse', '-Comparacao', 'vulkan'), @('-Estresse', '-Comparacao', 'gles3'))) {
            $r = Rodar 'gerar-apk.ps1' $argumentos
            if ($r.Codigo -ne 0) { throw "não consegui gerar o APK ($($argumentos -join ' '))" }
        }
    }

    # 1. APK normal: save e desempenho do jogo de verdade.
    Medir $celular 'normal' $apkNormal 2 -LerSave
    # 2. Cena de estresse a 60 fps (como o jogo roda).
    Medir $celular 'estresse-60fps' $apkEstresse 3
    # 3. Vulkan x OpenGL ES 3 na cena de estresse, sem limite de fps (quem renderiza mais rápido).
    Medir $celular 'estresse-vulkan-sem-limite' $apkEstresseVulkan 2
    Medir $celular 'estresse-gles3-sem-limite' $apkEstresseGles 2
} catch {
    $falhas++
    $resumo.Add("O script parou com um problema: $($_.Exception.Message)")
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    $saida = 3
} finally {
    # Sempre: volta o jogo normal para o celular (o save do jogador não é tocado pelas cenas de teste)
    # e escreve o resumo, mesmo que alguma etapa tenha falhado.
    if ($celular -and (Test-Path $apkNormal)) {
        try {
            Write-Titulo 'Voltando o APK normal'
            $volta = Rodar 'instalar.ps1' @('-Apk', $apkNormal, '-Serial', $celular)
            if ($volta.Codigo -ne 0) { $falhas++; $resumo.Add('Não consegui voltar o APK normal.') }
        } catch { $falhas++; $resumo.Add("Não consegui voltar o APK normal: $($_.Exception.Message)") }
    }
    if ($resumo.Count -gt 0 -and (Test-Path $pasta)) {
        try {
            [IO.File]::WriteAllLines((Join-Path $pasta 'resumo.txt'), $resumo, (New-Object Text.UTF8Encoding $true))
            Write-Titulo 'Resumo'
            $resumo | ForEach-Object { Write-Host $_ }
            Write-Host "Prints, logs e resumo em: $pasta" -ForegroundColor DarkGray
        } catch {
            $saida = 3
            Write-Host "Não consegui gravar o resumo: $($_.Exception.Message)" -ForegroundColor Red
        }
    }
}
if ($saida -ne 0) { exit $saida }
if ($falhas -gt 0) { exit 1 }
if ($abaixo -gt 0) { exit 2 }
exit 0
