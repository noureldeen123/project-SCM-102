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
                    dotnet build ".\\service-a\\ServiceA.Bookings\\ServiceA.Bookings.csproj" -c Release
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    dotnet build ".\\service-b\\ServiceB.Capacity\\ServiceB.Capacity.csproj" -c Release
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage("Run Tests") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    & ".\\tests\\run-all-tests.ps1" -ValidResourceId "103-R1"
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage("Build Docker Images") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    docker build -t "$env:SERVICE_A_IMAGE:$env:IMAGE_TAG" -f ".\\service-a\\Dockerfile" ".\\service-a"
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    docker build -t "$env:SERVICE_B_IMAGE:$env:IMAGE_TAG" -f ".\\service-b\\Dockerfile" ".\\service-b"
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                '''
            }
        }

        stage("Deploy to Kubernetes") {
            steps {
                powershell '''
                    $ErrorActionPreference = "Stop"
                    kubectl apply -f ".\\k8s\\scm-102-manifests.yaml" -n $env:NAMESPACE
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    kubectl rollout restart deployment -n $env:NAMESPACE
                    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
                    kubectl rollout status deployment -n $env:NAMESPACE --timeout=120s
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
