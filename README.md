# SCM-102 Distributed Microservices & API Integration

## Assignment Overview
- **Course:** Software Configuration Management (SCM-102)
- **Assignment Number (N):** 102
- **Project & Services:** Events (Booking / Ticket Capacity) — `ServiceA.Bookings` (REST, SOAP 1.1, WebSocket) and `ServiceB.Capacity` (gRPC)
- **Business Rule Limit:** Reserve no more than 3 seats per booking; `PUT` and `DELETE` restricted to `Admin` role
- **Initial Capacities:** Configured in `assignment-config.json` and seeded in `ServiceB.Capacity`
- **Kubernetes Namespace:** `scm-102`

## Tooling & Dependencies
- .NET SDK (`net11.0`), ASP.NET Core, gRPC (`Grpc.AspNetCore` / `Grpc.Net.Client`), CoreWCF (SOAP 1.1)
- Docker and local Kubernetes cluster (`kubectl`)
- PowerShell and Git

## Setup & Local Execution
1. Review `assignment-config.json` and supply runtime configuration/secrets via environment variables or Kubernetes `Secret` (no secrets committed in Git).
2. Build services:
   ```powershell
   dotnet build ".\service-a\ServiceA.Bookings\ServiceA.Bookings.csproj"
   dotnet build ".\service-b\ServiceB.Capacity\ServiceB.Capacity.csproj"
   ```

## Token Generation & Authentication
- Request a JWT token via `POST /api/auth/token` using dummy test accounts (`student1` for `User` role or `admin` for `Admin` role).
- Include `Authorization: Bearer <token>` on protected REST requests and WebSocket handshakes.

## Deployment & CI/CD Pipeline
- Build Docker images, apply Kubernetes manifests in namespace `scm-102`, and verify rolling updates.
- Run the automated pipeline script (`.\ci-cd.ps1`), which executes tests, builds/deploys on success, stops on failure, and writes execution logs to `.\logs\ci-cd-execution.log`.

## Testing & Verification Logs
- Run executable API, security, business-rule, and SOAP checks via `.\tests\run-all-tests.ps1` (output saved to `.\tests\test-results.log`).
- Keep cluster and pipeline logs/screenshots in the repository without secrets.

## External Code & Sources
- Official Microsoft .NET, ASP.NET Core, gRPC, CoreWCF, Docker, and Kubernetes documentation.
