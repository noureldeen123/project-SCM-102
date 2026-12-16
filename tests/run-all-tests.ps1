param(
    [string]$BaseUrl = "http://localhost:8080",
    [string]$SoapUrl = "http://localhost:8080/soap/availability.svc",
    [string]$ValidResourceId = "103-R1",
    [string]$InvalidResourceId = "INVALID-RES-999",
    [string]$UserName = "student1",
    [string]$AdminName = "admin",
    [string]$Password = "scm102pass",
    [string]$LogPath = ".\tests\test-results.log"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$lines = New-Object System.Collections.Generic.List[string]
function Record-Result {
    param([string]$Name, [bool]$Passed, [string]$Details)
    $status = if ($Passed) { "PASS" } else { "FAIL" }
    $entry = "[{0}] [{1}] {2} - {3}" -f (Get-Date -Format "yyyy-MM-dd HH:mm:ss"), $status, $Name, $Details
    $lines.Add($entry)
    Write-Host $entry -ForegroundColor $(if ($Passed) { "Green" } else { "Red" })
}

function Invoke-HttpCheck {
    param(
        [string]$Method,
        [string]$Uri,
        [string]$Token = "",
        [object]$Body = $null
    )
    $headers = @{}
    if (-not [string]::IsNullOrWhiteSpace($Token)) {
        $headers["Authorization"] = "Bearer $Token"
    }
    $jsonBody = $null
    if ($null -ne $Body) {
        $jsonBody = ($Body | ConvertTo-Json -Depth 5)
    }

    try {
        $params = @{
            Method          = $Method
            Uri             = $Uri
            Headers         = $headers
            UseBasicParsing = $true
        }
        if ($null -ne $jsonBody) {
            $params["ContentType"] = "application/json"
            $params["Body"] = $jsonBody
        }
        $res = Invoke-WebRequest @params
        return [PSCustomObject]@{
            StatusCode = [int]$res.StatusCode
            Content    = [string]$res.Content
        }
    }
    catch [System.Net.WebException] {
        $webRes = $_.Exception.Response
        if ($null -ne $webRes) {
            $code = [int]$webRes.StatusCode
            $stream = $webRes.GetResponseStream()
            $text = ""
            if ($null -ne $stream) {
                $reader = New-Object System.IO.StreamReader($stream)
                $text = $reader.ReadToEnd()
                $reader.Close()
            }
            return [PSCustomObject]@{
                StatusCode = $code
                Content    = $text
            }
        }
        throw
    }
}

try {
    $noTokenRes = Invoke-HttpCheck -Method "GET" -Uri "$BaseUrl/api/bookings"
    Record-Result -Name "JWT Missing Rejected (401)" -Passed ($noTokenRes.StatusCode -eq 401) -Details "Status=$($noTokenRes.StatusCode)"

    $badTokenRes = Invoke-HttpCheck -Method "GET" -Uri "$BaseUrl/api/bookings" -Token "invalid.jwt.token"
    Record-Result -Name "JWT Invalid Rejected (401)" -Passed ($badTokenRes.StatusCode -eq 401) -Details "Status=$($badTokenRes.StatusCode)"

    $userAuth = (Invoke-HttpCheck -Method "POST" -Uri "$BaseUrl/api/auth/token" -Body @{ Username = $UserName; Password = $Password }).Content | ConvertFrom-Json
    $adminAuth = (Invoke-HttpCheck -Method "POST" -Uri "$BaseUrl/api/auth/token" -Body @{ Username = $AdminName; Password = $Password }).Content | ConvertFrom-Json
    $userToken = $userAuth.accessToken
    $adminToken = $adminAuth.accessToken
    Record-Result -Name "JWT Tokens Issued" -Passed (-not [string]::IsNullOrWhiteSpace($userToken) -and -not [string]::IsNullOrWhiteSpace($adminToken)) -Details "User & Admin tokens acquired"

    $resetRes = Invoke-HttpCheck -Method "POST" -Uri "$BaseUrl/api/bookings/reset" -Token $adminToken
    Record-Result -Name "Reset Initial State" -Passed ($resetRes.StatusCode -eq 200) -Details "Status=$($resetRes.StatusCode)"

    $overRuleRes = Invoke-HttpCheck -Method "POST" -Uri "$BaseUrl/api/bookings" -Token $userToken -Body @{
        ResourceId   = $ValidResourceId
        CustomerName = "Boundary Test"
        Seats        = 99
    }
    Record-Result -Name "Business Rule Boundary Rejected (400)" -Passed ($overRuleRes.StatusCode -eq 400) -Details "Status=$($overRuleRes.StatusCode)"

    $createRes = Invoke-HttpCheck -Method "POST" -Uri "$BaseUrl/api/bookings" -Token $userToken -Body @{
        ResourceId   = $ValidResourceId
        CustomerName = "Test Student"
        Seats        = 1
    }
        $createdObj = $createRes.Content | ConvertFrom-Json
    $bookingId = $null
    if ($createdObj.PSObject.Properties.Match("booking").Count -gt 0 -and $null -ne $createdObj.booking -and $createdObj.booking.PSObject.Properties.Match("id").Count -gt 0) {
        $bookingId = $createdObj.booking.id
    } elseif ($createdObj.PSObject.Properties.Match("id").Count -gt 0) {
        $bookingId = $createdObj.id
    } elseif ($createdObj.PSObject.Properties.Match("bookingId").Count -gt 0) {
        $bookingId = $createdObj.bookingId
    } else {
        throw "Could not find booking ID in response: $($createRes.Content)"
    }
    Record-Result -Name "REST POST Create (201)" -Passed ($createRes.StatusCode -eq 201 -and -not [string]::IsNullOrWhiteSpace($bookingId)) -Details "Id=$bookingId"

    $getRes = Invoke-HttpCheck -Method "GET" -Uri "$BaseUrl/api/bookings/$bookingId" -Token $userToken
    Record-Result -Name "REST GET By ID (200)" -Passed ($getRes.StatusCode -eq 200) -Details "Status=$($getRes.StatusCode)"

    $userPutRes = Invoke-HttpCheck -Method "PUT" -Uri "$BaseUrl/api/bookings/$bookingId" -Token $userToken -Body @{ Seats = 2 }
    Record-Result -Name "Non-Admin PUT Forbidden (403)" -Passed ($userPutRes.StatusCode -eq 403) -Details "Status=$($userPutRes.StatusCode)"

    $userDelRes = Invoke-HttpCheck -Method "DELETE" -Uri "$BaseUrl/api/bookings/$bookingId" -Token $userToken
    Record-Result -Name "Non-Admin DELETE Forbidden (403)" -Passed ($userDelRes.StatusCode -eq 403) -Details "Status=$($userDelRes.StatusCode)"

    $adminPutRes = Invoke-HttpCheck -Method "PUT" -Uri "$BaseUrl/api/bookings/$bookingId" -Token $adminToken -Body @{ Seats = 2 }
    Record-Result -Name "Admin PUT Update (200)" -Passed ($adminPutRes.StatusCode -eq 200) -Details "Status=$($adminPutRes.StatusCode)"

    $adminDelRes = Invoke-HttpCheck -Method "DELETE" -Uri "$BaseUrl/api/bookings/$bookingId" -Token $adminToken
    Record-Result -Name "Admin DELETE Release (200)" -Passed ($adminDelRes.StatusCode -eq 200) -Details "Status=$($adminDelRes.StatusCode)"

    $soapValidXml = @"
<?xml version="1.0" encoding="utf-8"?>
<soapenv:Envelope xmlns:soapenv="http://schemas.xmlsoap.org/soap/envelope/" xmlns:avl="http://scm102.edu/availability/soap">
  <soapenv:Header/>
  <soapenv:Body>
    <avl:GetAvailability>
      <avl:resourceId>$ValidResourceId</avl:resourceId>
    </avl:GetAvailability>
  </soapenv:Body>
</soapenv:Envelope>
"@
    $soapOk = Invoke-WebRequest -Method "POST" -Uri $SoapUrl -UseBasicParsing -ContentType "text/xml; charset=utf-8" -Headers @{ SOAPAction = '"http://scm102.edu/availability/soap/IAvailabilitySoapService/GetAvailability"' } -Body $soapValidXml
    Record-Result -Name "SOAP Valid Availability Response (200)" -Passed ([int]$soapOk.StatusCode -eq 200) -Details "Status=$([int]$soapOk.StatusCode)"

    $soapFaultXml = $soapValidXml -replace [regex]::Escape($ValidResourceId), $InvalidResourceId
    $faultContent = ""
    $faultCode = 500
    try {
        $soapFaultRes = Invoke-WebRequest -Method "POST" -Uri $SoapUrl -UseBasicParsing -ContentType "text/xml; charset=utf-8" -Headers @{ SOAPAction = '"http://scm102.edu/availability/soap/IAvailabilitySoapService/GetAvailability"' } -Body $soapFaultXml
        $faultContent = [string]$soapFaultRes.Content
        $faultCode = [int]$soapFaultRes.StatusCode
    }
    catch [System.Net.WebException] {
        $webRes = $_.Exception.Response
        if ($null -ne $webRes) {
            $faultCode = [int]$webRes.StatusCode
            $stream = $webRes.GetResponseStream()
            if ($null -ne $stream) {
                $reader = New-Object System.IO.StreamReader($stream)
                $faultContent = $reader.ReadToEnd()
                $reader.Close()
            }
        }
    }
    Record-Result -Name "SOAP Invalid Resource Fault" -Passed (($faultCode -eq 500) -or ($faultContent -match "Fault")) -Details "Status=$faultCode"

    if ($lines -match "\[FAIL\]") {
        exit 1
    }
}
finally {
    $lines | Set-Content -Path $LogPath -Encoding UTF8
}
