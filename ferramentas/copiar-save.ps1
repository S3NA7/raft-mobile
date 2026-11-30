# copiar-save.ps1 — copia o save do celular para o PC e confere cada arquivo. NÃO instala, NÃO apaga e NÃO muda nada
# no celular. Use sempre antes de instalar uma versão que muda o formato do save.
#
# Como usar (na pasta C:\RAFT-MOBILE):
#   powershell -ExecutionPolicy Bypass -File ferramentas\copiar-save.ps1 -Serial 192.168.0.6:45533 -Rotulo antes
#
# Guarda em ferramentas\externas\saves-celular\<data-hora>-<rótulo> (fora do Git) e compara o SHA-256 de cada arquivo
# de save com o do celular.
# Código de saída: 0 = copiado e conferido · 1 = alguma cópia está diferente ou incompleta · 2 = não há save no celular ·
#                  3 = problema no script · 4 = celular não encontrado.

param(
    [string]$Serial,
    [ValidatePattern('^[a-z0-9-]+$')][string]$Rotulo = 'copia',
    [string]$Pacote = 'br.jogo.jangada'
)

. (Join-Path $PSScriptRoot '_comum.ps1')

try {
    Write-Titulo 'Copiar o save do celular'
    $celular = Select-Celular $Serial
    if (-not $celular) { exit 4 }

    $origem = "/sdcard/Android/data/$Pacote/files"
    $lista = Invoke-Adb @('-s', $celular, 'shell', 'ls', '-1', $origem)
    if ($lista.Codigo -ne 0) {
        Write-Host "Não consegui ler a pasta do jogo no celular: $($lista.Texto)" -ForegroundColor Red
        exit 1
    }
    $arquivos = @($lista.Texto -split "`r?`n" | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^save[0-9]+\.json' })
    if ($arquivos.Count -eq 0) {
        Write-Host "Não há nenhum save em $origem" -ForegroundColor Yellow
        exit 2
    }

    $destino = Join-Path $PSScriptRoot ('externas\saves-celular\{0}-{1}' -f (Get-Date -Format 'yyyyMMdd-HHmmss'), $Rotulo)
    New-Item -ItemType Directory -Force $destino | Out-Null
    $tudoIgual = $true
    foreach ($nome in $arquivos) {
        $copia = Join-Path $destino $nome
        $r = Invoke-Adb @('-s', $celular, 'pull', "$origem/$nome", $copia)
        $soma = Invoke-Adb @('-s', $celular, 'shell', 'sha256sum', "$origem/$nome")
        $noCelular = if ($soma.Codigo -eq 0 -and $soma.Texto -match '^([0-9a-fA-F]{64})') { $Matches[1].ToLowerInvariant() } else { '' }
        $noPc = if ($r.Codigo -eq 0 -and (Test-Path $copia)) { (Get-FileHash $copia -Algorithm SHA256).Hash.ToLowerInvariant() } else { '' }
        $igual = $noPc -ne '' -and $noPc -eq $noCelular
        if (-not $igual) { $tudoIgual = $false }
        $tamanho = if (Test-Path $copia) { (Get-Item $copia).Length } else { 0 }
        Write-Host ("  {0}: {1} bytes, {2}" -f $nome, $tamanho, $(if ($igual) { 'igual ao do celular' } else { 'DIFERENTE ou não copiado' })) `
            -ForegroundColor $(if ($igual) { 'Green' } else { 'Red' })
    }
    Write-Host "Pasta: $destino"
    if (-not $tudoIgual) {
        Write-Host 'PARE: não instale nada no celular. Alguma cópia não bate com o original.' -ForegroundColor Red
        exit 1
    }
    Write-Host "Os $($arquivos.Count) arquivos foram copiados e conferidos." -ForegroundColor Green
    exit 0
} catch {
    Write-Host "O script parou com um problema: $($_.Exception.Message)" -ForegroundColor Red
    exit 3
}
