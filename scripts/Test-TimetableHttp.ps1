# Use only with a disposable QA database; writes a recurring meeting to the seeded PRN211-01 class.
param([string]$BaseUrl = 'http://localhost:5199')
$ErrorActionPreference = 'Stop'
function Token($html) {
    [System.Net.WebUtility]::HtmlDecode([regex]::Match($html, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"').Groups[1].Value)
}
function Login($email, $password) {
    $page = Invoke-WebRequest "$BaseUrl/Identity/Account/Login" -SessionVariable loginSession
    $response = Invoke-WebRequest "$BaseUrl/Identity/Account/Login" -WebSession $loginSession -Method Post -Body @{'Input.Email'=$email;'Input.Password'=$password;'__RequestVerificationToken'=(Token $page.Content)}
    if ($response.Content -notmatch 'account-toggle') { throw "Login failed: $email" }
    return $loginSession
}
function Check($condition, $message) { if (-not $condition) { throw $message }; Write-Output "PASS: $message" }
function Option($html, $name, $label) {
    $select = [regex]::Match($html, "(?s)<select[^>]*name=`"$name`"[^>]*>(.*?)</select>").Groups[1].Value
    [regex]::Match($select, "<option value=`"([^`"]+)`">[^<]*$label[^<]*</option>").Groups[1].Value
}

$admin = Login 'admin@sims.com' 'Admin@123'
$list = Invoke-WebRequest "$BaseUrl/CourseSections" -WebSession $admin
$row = [regex]::Match($list.Content, '(?s)<tr><td><strong>PRN211-01</strong>.*?</tr>').Value
$id = [regex]::Match($row, '/CourseSections/Schedule/([^"?]+)').Groups[1].Value
Check ([bool]$id) 'Admin can open schedule editor for a section'
$editor = Invoke-WebRequest "$BaseUrl/CourseSections/Schedule/$id" -WebSession $admin
$body = @{SectionId=$id;'Meetings[0].DayOfWeek'=1;'Meetings[0].StartTime'='08:00';'Meetings[0].EndTime'='10:00';'Meetings[0].Room'='A-201';'__RequestVerificationToken'=(Token $editor.Content)}
$saved = Invoke-WebRequest "$BaseUrl/CourseSections/Schedule/$id" -WebSession $admin -Method Post -Body $body
Check ($saved.Content -match 'alert alert-success' -and $saved.Content -match 'value="A-201"') 'Admin saves recurring meeting'
$student = Login 'student@sims.com' 'Student@123'
$calendar = Invoke-WebRequest "$BaseUrl/Timetable?week=2026-11-23" -WebSession $student
Check ($calendar.Content -match 'PRN211-01' -and $calendar.Content -match 'A-201') 'Student sees enrolled class on weekly timetable'
$teacher = Login 'faculty@sims.com' 'Faculty@123'
$calendar = Invoke-WebRequest "$BaseUrl/Timetable?week=2026-11-23" -WebSession $teacher
Check ($calendar.Content -match 'PRN211-01') 'Assigned faculty sees teaching schedule'
$other = Login 'faculty2@sims.com' 'Faculty@123'
$calendar = Invoke-WebRequest "$BaseUrl/Timetable?week=2026-11-23" -WebSession $other
Check ($calendar.Content -notmatch 'PRN211-01') 'Other faculty cannot see unrelated class schedule'
$forbidden = Invoke-WebRequest "$BaseUrl/CourseSections/Schedule/$id" -WebSession $student -MaximumRedirection 0 -SkipHttpErrorCheck -ErrorAction SilentlyContinue
Check ($forbidden.StatusCode -eq 403 -or $forbidden.Headers.Location -match 'AccessDenied') 'Student cannot edit schedules'
$body['Meetings[0].EndTime']='07:00'
$invalid = Invoke-WebRequest "$BaseUrl/CourseSections/Schedule/$id" -WebSession $admin -Method Post -Body $body
Check ($invalid.Content -match 'validation-summary-errors') 'Invalid time rejected in schedule form'
$calendar = Invoke-WebRequest "$BaseUrl/Timetable?week=2027-01-04" -WebSession $student
Check ($calendar.Content -notmatch 'PRN211-01') 'No recurring event outside semester'
$badDate = Invoke-WebRequest "$BaseUrl/Timetable?week=not-a-date" -WebSession $student -SkipHttpErrorCheck
Check ($badDate.StatusCode -eq 400) 'Invalid week query rejected'
foreach($path in @('/css/site.css','/js/schedule.js')) { $asset=Invoke-WebRequest "$BaseUrl$path"; Check ($asset.StatusCode -eq 200) "Asset loads: $path" }
