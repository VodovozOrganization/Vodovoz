param(
    [string]$Image = "docker.vod.qsolution.ru:5100/aspnet-5-new-ssl-russianca:latest"
)

$ErrorActionPreference = "Stop"

Push-Location $PSScriptRoot
try {
    docker build -t $Image .
    if($LASTEXITCODE -ne 0) {
        throw "docker build завершился с кодом $LASTEXITCODE"
    }

    docker push $Image
    if($LASTEXITCODE -ne 0) {
        throw "docker push завершился с кодом $LASTEXITCODE"
    }
}
finally {
    Pop-Location
}
