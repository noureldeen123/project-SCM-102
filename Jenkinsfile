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
                    $projB = Join-Path $ws "service-b/ServiceB.Capacity/ServiceB.Capacity.csproj"
                    $testScript = Join-Path $ws "tests/run-all-tests.ps1"
                    $logsDir = Join-Path $ws "logs"
                    New-Item -ItemType Directory -Path $logsDir -Force | Out-Null
                    $appAOut = Join-Path $logsDir "service-a-stdout.log"
                    $appAErr = Join-Path $logsDir "service-a-stderr.log"
                    $appBOut = Join-Path $logsDir "service-b-stdout.log"
                    $appBErr = Join-Path $logsDir "service-b-stderr.log"

                    $env:CapacityGrpc__Url = "http://127.0.0.1:5045"

                    $appB = Start-Process -FilePath "dotnet" -ArgumentList @("run", "--project", $projB, "-c", "Release", "--no-build", "--no-launch-profile", "--urls", "http://127.0.0.1:5045") -RedirectStandardOutput $appBOut -RedirectStandardError $appBErr -PassThru -WindowStyle Hidden
                    $appA = Start-Process -FilePath "dotnet" -ArgumentList @("run", "--project", $projA, "-c", "Release", "--no-build", "--no-launch-profile", "--urls", "http://127.0.0.1:18080") -RedirectStandardOutput $appAOut -RedirectStandardError $appAErr -PassThru -WindowStyle Hidden
                    try {
                        for ($i = 0; $i -lt 25; $i++) {
                            if ($appA.HasExited) { break }
                            try {
                                $null = Invoke-WebRequest -Uri "http://127.0.0.1:18080/api/bookings" -UseBasicParsing -TimeoutSec 2 -ErrorAction Stop
                                break
                            }
                            catch {
                                if ($_.Exception.Response) { break }
                            }
                            Start-Sleep -Seconds 1
                        }

                        & $testScript -BaseUrl "http://127.0.0.1:18080" -SoapUrl "http://127.0.0.1:18080/soap/availability.svc" -ValidResourceId "102-R1"
                        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    }
                    catch {
                        if (Test-Path $appAOut) { Write-Host "=== ServiceA STDOUT ==="; Get-Content $appAOut }
                        if (Test-Path $appAErr) { Write-Host "=== ServiceA STDERR ==="; Get-Content $appAErr }
                        if (Test-Path $appBOut) { Write-Host "=== ServiceB STDOUT ==="; Get-Content $appBOut }
                        if (Test-Path $appBErr) { Write-Host "=== ServiceB STDERR ==="; Get-Content $appBErr }
                        throw
                    }
                    finally {
                        foreach ($p in @($appA, $appB)) {
                            if ($p -and -not $p.HasExited) {
                                Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
                            }
                        }
                    }
                '''
            }
        }

        stage("Build Docker Images") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    $dockerCmd = Get-Command docker -ErrorAction SilentlyContinue
                    if (-not $dockerCmd) {
                        $pf = [Environment]::GetFolderPath("ProgramFiles")
                        $lad = [Environment]::GetFolderPath("LocalApplicationData")
                        $candidates = @(
                            "$pf/Docker/Docker/resources/bin/docker.exe",
                            "$lad/Programs/Docker/Docker/resources/bin/docker.exe",
                            "C:/ProgramData/chocolatey/bin/docker.exe"
                        )
                        $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
                        if (-not $found) {
                        Write-Warning "docker.exe not found in PATH or common locations. Skipping Docker image build on this host."
                        return
                    }
                        $dockerExe = $found
                    } else {
                        $dockerExe = $dockerCmd.Source
                    }

                    $dfA = Join-Path (Get-Location) "service-a/Dockerfile"
                    $ctxA = Join-Path (Get-Location) "service-a"
                    $dfB = Join-Path (Get-Location) "service-b/Dockerfile"
                    $ctxB = Join-Path (Get-Location) "service-b"
                    & $dockerExe build -t "$env:SERVICE_A_IMAGE:$env:IMAGE_TAG" -f $dfA $ctxA
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    & $dockerExe build -t "$env:SERVICE_B_IMAGE:$env:IMAGE_TAG" -f $dfB $ctxB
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
                        if (-not $found) {
                        Write-Warning "kubectl.exe not found in PATH or common locations. Skipping Kubernetes deployment on this host."
                        return
                    }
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