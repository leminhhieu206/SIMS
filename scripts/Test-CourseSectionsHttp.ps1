# Run only against the disposable QA instance described in README. Creates a class and a graded enrollment.
param([string]$BaseUrl = 'http://localhost:5198')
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
$create = Invoke-WebRequest "$BaseUrl/CourseSections/Create" -WebSession $admin
$course = Option $create.Content 'CourseId' 'MGT101'
$semester = Option $create.Content 'SemesterId' 'Fall 2026'
$faculty = Option $create.Content 'FacultyId' 'F123'
Check ($course -and $semester -and $faculty) 'Create form contains courses, semesters and faculty names'
$code = 'QA-' + [guid]::NewGuid().ToString('N').Substring(0,8).ToUpperInvariant()
$body = @{ Code=$code;CourseId=$course;SemesterId=$semester;FacultyId=$faculty;Capacity=1;IsOpen='true';'__RequestVerificationToken'=(Token $create.Content) }
$created = Invoke-WebRequest "$BaseUrl/CourseSections/Create" -WebSession $admin -Method Post -Body $body
Check ($created.Content -match $code) 'Admin creates a section'
$row = [regex]::Match($created.Content, "(?s)<tr><td><strong>$code</strong>.*?</tr>").Value
$sectionId = [regex]::Match($row, '/CourseSections/Edit/([^"?]+)').Groups[1].Value
Check ([bool]$sectionId) 'Created section has an edit route'
$edit = Invoke-WebRequest "$BaseUrl/CourseSections/Edit/$sectionId" -WebSession $admin
Check ($edit.Content -match 'value="MGT' -or $edit.Content -match 'selected="selected"') 'Edit form loads selected data'
$duplicate = Invoke-WebRequest "$BaseUrl/CourseSections/Create" -WebSession $admin -Method Post -Body $body
Check ($duplicate.Content -match 'validation-summary-errors') 'Duplicate class code is rejected'
$student = Login 'student@sims.com' 'Student@123'
$registration = Invoke-WebRequest "$BaseUrl/StudentPortal/Registration" -WebSession $student
Check ($registration.Content -match $code) 'Student sees open section'
$enrolled = Invoke-WebRequest "$BaseUrl/StudentPortal/Enroll" -WebSession $student -Method Post -Body @{sectionId=$sectionId;'__RequestVerificationToken'=(Token $registration.Content)}
Check ($enrolled.Content -match 'alert alert-success') 'Student registers into section'
$teacher = Login 'faculty@sims.com' 'Faculty@123'
$classes = Invoke-WebRequest "$BaseUrl/Faculty" -WebSession $teacher
Check ($classes.Content -match $code) 'Assigned faculty sees section'
$grades = Invoke-WebRequest "$BaseUrl/Faculty/CourseGrades/$sectionId" -WebSession $teacher
$enrollmentId = [regex]::Match($grades.Content, 'name="updates\[0\].EnrollmentId" value="([^"]+)"').Groups[1].Value
Check ([bool]$enrollmentId) 'Section roster contains registered student'
$saved = Invoke-WebRequest "$BaseUrl/Faculty/SaveGrades" -WebSession $teacher -Method Post -Body @{sectionId=$sectionId;'updates[0].EnrollmentId'=$enrollmentId;'updates[0].Grade'='8.5';'__RequestVerificationToken'=(Token $grades.Content)}
Check ($saved.Content -match 'value="8.5"') 'Assigned faculty saves grade'
$otherTeacher = Login 'faculty2@sims.com' 'Faculty@123'
$denied = Invoke-WebRequest "$BaseUrl/Faculty/CourseGrades/$sectionId" -WebSession $otherTeacher -MaximumRedirection 0 -SkipHttpErrorCheck -ErrorAction SilentlyContinue
Check ($denied.StatusCode -eq 403 -or $denied.Headers.Location -match 'AccessDenied') 'Other faculty cannot read section roster'
$drop = Invoke-WebRequest "$BaseUrl/StudentPortal/Drop" -WebSession $student -Method Post -Body @{sectionId=$sectionId;'__RequestVerificationToken'=(Token $enrolled.Content)}
Check ($drop.Content -match 'alert alert-danger') 'Graded enrollment cannot be dropped'
$unauthorized = Invoke-WebRequest "$BaseUrl/CourseSections/Create" -WebSession $student -MaximumRedirection 0 -SkipHttpErrorCheck -ErrorAction SilentlyContinue
Check ($unauthorized.StatusCode -eq 403 -or $unauthorized.Headers.Location -match 'AccessDenied') 'Student cannot create sections'

