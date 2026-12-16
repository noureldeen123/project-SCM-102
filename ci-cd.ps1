param(
    [string]$Namespace = "scm-102",
    [string]$Tag = "v1.0.0",
    [string]$ServiceAImage = "service-a-bookings",
    [string]$ServiceBImage = "service-b-capacity",
    [string]$BaseUrl = "http://localhost:8080",
    [string]$SoapUrl = "http://localhost:8080/soap/availability.svc",
    [string]$ValidResourceId = "103-R1",
    [string]$LogFile = ".\logs\ci-cd-execution.log"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$log = New-Object System.Collections.Generic.List[string]
function Write-StepLog {
    param([string]$Stage, [string]$Message, [string]$Level = "INFO")
    $line = "[{0}] [{1}] [{2}] {3}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $Level, $Stage, $Message
    $log.Add($line)
    Write-Host $line
}

try {
    Write-StepLog -Stage "GIT" -Message "Checking current commit and working tree status"
    $headCommit = (git rev-parse --short HEAD).Trim()
    Write-StepLog -Stage "GIT" -Message "HEAD commit: $headCommit"

    Write-StepLog -Stage "BUILD-NET" -Message "Building .NET projects in Release configuration"
    dotnet build ".\service-a\ServiceA.Bookings\ServiceA.Bookings.csproj" -c Release
    if ($LASTEXITCODE -ne 0) { throw "ServiceA build failed with exit code $LASTEXITCODE" }

    dotnet build ".\service-b\ServiceB.Capacity\ServiceB.Capacity.csproj" -c Release
    if ($LASTEXITCODE -ne 0) { throw "ServiceB build failed with exit code $LASTEXITCODE" }

    Write-StepLog -Stage "TEST" -Message "Running executable test suite (.\tests\run-all-tests.ps1)"
    & ".\tests\run-all-tests.ps1" -BaseUrl $BaseUrl -SoapUrl $SoapUrl -ValidResourceId $ValidResourceId
    if ($LASTEXITCODE -ne 0) { throw "Test suite failed with exit code $LASTEXITCODE" }

    Write-StepLog -Stage "DOCKER" -Message "Building version-tagged Docker images ($Tag)"
    docker build -t "${ServiceAImage}:$Tag" -f ".\service-a\Dockerfile" ".\service-a"
    if ($LASTEXITCODE -ne 0) { throw "Docker build failed for $ServiceAImage" }

    docker build -t "${ServiceBImage}:$Tag" -f ".\service-b\Dockerfile" ".\service-b"
    if ($LASTEXITCODE -ne 0) { throw "Docker build failed for $ServiceBImage" }

    Write-StepLog -Stage "DEPLOY-K8S" -Message "Applying Kubernetes manifests and restarting deployments in namespace '$Namespace'"
    kubectl apply -f ".\k8s\scm-102-manifests.yaml" -n $Namespace
    if ($LASTEXITCODE -ne 0) { throw "kubectl apply failed" }

    kubectl rollout restart deployment -n $Namespace
    if ($LASTEXITCODE -ne 0) { throw "kubectl rollout restart failed" }

    kubectl rollout status deployment -n $Namespace --timeout=120s
    if ($LASTEXITCODE -ne 0) { throw "kubectl rollout status failed" }

    Write-StepLog -Stage "DONE" -Message "CI/CD pipeline completed successfully" -Level "SUCCESS"
}
catch {
    Write-StepLog -Stage "STOP" -Message $_.Exception.Message -Level "ERROR"
    $log | Set-Content -Path $LogFile -Encoding UTF8
    exit 1
}

$log | Set-Content -Path $LogFile -Encoding UTF8
