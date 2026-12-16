pipeline {
    agent any

    environment {
        NAMESPACE = "scm-102"
        IMAGE_TAG = "v1.0.0"
        SERVICE_A_IMAGE = "service-a-bookings"
        SERVICE_B_IMAGE = "service-b-capacity"
    }

    stages {
        stage("Checkout") {
            steps {
                checkout scm
            }
        }

        stage("Build .NET Services") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    $projA = Join-Path (Get-Location) "service-a/ServiceA.Bookings/ServiceA.Bookings.csproj"
                    $projB = Join-Path (Get-Location) "service-b/ServiceB.Capacity/ServiceB.Capacity.csproj"
                    dotnet build $projA -c Release
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    dotnet build $projB -c Release
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage("Run Tests") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    $ws = (Get-Location).Path
                    $projA = Join-Path $ws "service-a/ServiceA.Bookings/ServiceA.Bookings.csproj"
                    $testScript = Join-Path $ws "tests/run-all-tests.ps1"
                    $logsDir = Join-Path $ws "logs"
                    New-Item -ItemType Directory -Path $logsDir -Force | Out-Null
                    $appOut = Join-Path $logsDir "service-a-stdout.log"
                    $appErr = Join-Path $logsDir "service-a-stderr.log"

                    $app = Start-Process -FilePath "dotnet" -ArgumentList @("run", "--project", $projA, "-c", "Release", "--no-build", "--urls", "http://localhost:8080") -RedirectStandardOutput $appOut -RedirectStandardError $appErr -PassThru -WindowStyle Hidden
                    try {
                        $ready = $false
                        for ($i = 0; $i -lt 20; $i++) {
                            if ($app.HasExited) { break }
                            try {
                                $null = Invoke-WebRequest -Uri "http://localhost:8080" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
                                $ready = $true
                                break
                            }
                            catch {
                                $code = $null
                                if ($_.Exception.Response) {
                                    $code = [int]$_.Exception.Response.StatusCode
                                }
                                if ($code -ge 100 -and $code -lt 600) {
                                    $ready = $true
                                    break
                                }
                            }
                            Start-Sleep -Seconds 1
                        }

                        if (-not $ready) {
                            Write-Host "ServiceA.Bookings did not become ready on http://localhost:8080"
                            if (Test-Path $appOut) { Write-Host "--- STDOUT ---"; Get-Content $appOut }
                            if (Test-Path $appErr) { Write-Host "--- STDERR ---"; Get-Content $appErr }
                            exit 1
                        }

                        & $testScript -ValidResourceId "103-R1"
                        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    }
                    finally {
                        if ($app -and -not $app.HasExited) {
                            Stop-Process -Id $app.Id -Force -ErrorAction SilentlyContinue
                        }
                    }
                '''
            }
        }

        stage("Build Docker Images") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    $dfA = Join-Path (Get-Location) "service-a/Dockerfile"
                    $ctxA = Join-Path (Get-Location) "service-a"
                    $dfB = Join-Path (Get-Location) "service-b/Dockerfile"
                    $ctxB = Join-Path (Get-Location) "service-b"
                    docker build -t "$env:SERVICE_A_IMAGE:$env:IMAGE_TAG" -f $dfA $ctxA
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    docker build -t "$env:SERVICE_B_IMAGE:$env:IMAGE_TAG" -f $dfB $ctxB
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage("Deploy to Kubernetes") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    $kubectlCmd = Get-Command kubectl -ErrorAction SilentlyContinue
                    if (-not $kubectlCmd) {
                        $pf = [Environment]::GetFolderPath("ProgramFiles")
                        $lad = [Environment]::GetFolderPath("LocalApplicationData")
                        $candidates = @(
                            "$pf/Docker/Docker/resources/bin/kubectl.exe",
                            "$lad/Programs/kubectl/kubectl.exe",
                            "C:/ProgramData/chocolatey/bin/kubectl.exe"
                        )
                        $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
                        if (-not $found) { throw "kubectl.exe not found in PATH or common locations." }
                        $kubectlExe = $found
                    } else {
                        $kubectlExe = $kubectlCmd.Source
                    }
                    $manifests = Join-Path (Get-Location) "k8s/scm-102-manifests.yaml"
                    & $kubectlExe apply -f $manifests -n $env:NAMESPACE
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    & $kubectlExe rollout restart deployment -n $env:NAMESPACE
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    & $kubectlExe rollout status deployment -n $env:NAMESPACE --timeout=120s
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }
    }

    post {
        always {
            archiveArtifacts artifacts: "logs/*.log, tests/*.log", allowEmptyArchive: true
        }
    }
}