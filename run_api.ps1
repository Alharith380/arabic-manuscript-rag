$env:Database__ConnectionString = "Data Source=C:\Users\DELL\Desktop\ocr-rag\src\ManuscriptRag.API\manuscripts.db"
$env:Frontend__Path = "C:\Users\DELL\Desktop\ocr-rag\frontend"
$exe = "C:\Users\DELL\Desktop\ocr-rag\src\ManuscriptRag.API\bin\Debug\net8.0\ManuscriptRag.API.exe"
$argsList = @("--urls", "http://localhost:5211")
$proc = Start-Process -FilePath $exe -ArgumentList $argsList -WorkingDirectory "C:\Users\DELL\Desktop\ocr-rag\src\ManuscriptRag.API\bin\Debug\net8.0" -RedirectStandardOutput "C:\Users\DELL\Desktop\ocr-rag\server.log" -RedirectStandardError "C:\Users\DELL\Desktop\ocr-rag\server.err.log" -PassThru
Write-Output "pid=$($proc.Id)"