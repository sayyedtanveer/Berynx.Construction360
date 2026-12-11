$ErrorActionPreference = 'Stop'

$api = 'http://localhost:5000/api/v1'
$email = 'platform.uat@berynx.local'
$client = [Microsoft.PowerShell.Commands.WebRequestSession]::new()

function Invoke-UserApi([string]$route, [string]$method = 'GET', [object]$body = $null) {
    $request = @{ Uri = "$api$route"; Method = $method; WebSession = $client; TimeoutSec = 25 }
    if ($null -ne $body) {
        $request.ContentType = 'application/json'
        $request.Body = ConvertTo-Json -InputObject $body -Depth 6 -Compress
    }
    try { Invoke-RestMethod @request }
    catch { throw "Berynx rejected $method $route. Check the account, session, and workspace, then retry." }
}

try {
    $secure = Read-Host "Existing Berynx password for $email" -AsSecureString
    try {
        $password = [System.Net.NetworkCredential]::new('', $secure).Password
        $login = Invoke-UserApi '/m02/auth/login' 'POST' @{ email = $email; password = $password }
    }
    finally {
        $password = $null
        $secure.Dispose()
    }

    if ($login.requiresTenantSelection) {
        if (@($login.tenants).Count -ne 1) { throw 'Complete tenant selection in the Platform Admin browser.' }
        $login = Invoke-UserApi '/m02/auth/tenant-selection' 'POST' @{
            challengeToken = $login.challengeToken
            tenantId = $login.tenants[0].tenantId
        }
    }
    if ($login.requiresMfaSetup) { throw 'Complete the required MFA setup in Berynx before retrying.' }
    if ($login.requiresMfa) {
        $secureCode = Read-Host 'Berynx authenticator code' -AsSecureString
        try {
            $code = [System.Net.NetworkCredential]::new('', $secureCode).Password
            $login = Invoke-UserApi '/m02/auth/mfa' 'POST' @{ challengeToken = $login.challengeToken; code = $code }
        }
        finally {
            $code = $null
            $secureCode.Dispose()
        }
    }
    if (-not $login.accessToken) { throw 'Berynx did not issue a Platform Admin session.' }
    $client.Headers['Authorization'] = "Bearer $($login.accessToken)"
    $login = $null
    $session = Invoke-UserApi '/auth/session'
    if (-not $session.platform) { throw 'The session does not have Platform Admin access.' }

    $matches = @(Invoke-UserApi '/platform/tenants?page=1' | Where-Object { $_.name -ceq 'Local Client UAT' })
    if ($matches.Count -ne 1 -or $matches[0].plan -cne 'LOCAL-UAT') { throw 'The approved Local Client UAT subscription was not found.' }
    $tenantRoute = '/platform/tenants/' + ([guid]$matches[0].tenantId).ToString('D')
    $detail = Invoke-UserApi $tenantRoute
    $subscription = $detail.subscription
    if ($detail.name -cne 'Local Client UAT' -or $subscription.planCode -cne 'LOCAL-UAT' -or $detail.status -ne 'Active') {
        throw 'The existing active LOCAL-UAT subscription is required.'
    }

    $catalogue = @(Invoke-UserApi '/platform/modules')
    $wanted = @(1..19 | ForEach-Object { 'M{0:D2}' -f $_ })
    $available = @($catalogue | Where-Object { $_.isActive -and $_.moduleCode -in $wanted })
    if ($available.Count -ne 19) { throw 'The platform catalogue is missing an active Phase 1 module.' }
    $enabled = @($detail.entitlements | Where-Object isEnabled | ForEach-Object moduleCode)
    $pending = @($wanted | Where-Object { $_ -notin $enabled })
    if ($pending.Count -gt 0) {
        $plan = @(Invoke-UserApi '/platform/plans' | Where-Object { $_.planCode -ceq 'LOCAL-UAT' -and $_.isActive })
        if ($plan.Count -ne 1 -or $plan[0].version -ne $subscription.planVersion) {
            throw 'The plan definition changed. Review its current terms in Platform tenants before saving.'
        }
        $optional = @($catalogue | Where-Object { $_.isActive -and -not $_.isCore } | ForEach-Object moduleCode)
        $addOns = @($enabled + $wanted | Sort-Object -Unique | Where-Object {
            $_ -in $optional -and $_ -notin $plan[0].includedModules
        })
        Invoke-UserApi "$tenantRoute/subscription" 'PUT' @{
            planCode = $subscription.planCode
            addOnModules = $addOns
            startsAt = $subscription.startsAt
            endsAt = $subscription.endsAt
            status = $subscription.status
            version = $subscription.version
            reason = 'Owner-approved M01–M19 Local Client UAT coverage'
        } | Out-Null
    }

    $verified = Invoke-UserApi $tenantRoute
    $finalModules = @($verified.entitlements | Where-Object isEnabled | ForEach-Object moduleCode)
    if (@($wanted | Where-Object { $_ -notin $finalModules }).Count -gt 0) {
        throw 'The server did not return all 19 Phase 1 entitlements.'
    }
    Write-Output 'Local Client UAT: 19 Phase 1 modules enabled and verified.'
}
finally {
    if ($client.Headers.ContainsKey('Authorization')) {
        try { Invoke-UserApi '/m02/auth/logout' 'POST' | Out-Null } catch { }
        $client.Headers.Clear()
    }
}
