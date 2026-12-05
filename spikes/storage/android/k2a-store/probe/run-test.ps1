# One test of K2aStoreFilesTests, by name, in a product tree at master 7a728d2d with this
# directory's K2aStoreFilesTests.cs copied into tests\KeePassGate.Host.Tests\ and KeePass 2.62
# provided under .keepass\2.62. Run from that tree's root, unelevated:
#   powershell.exe -NoProfile -File <this file> -Test Write_the_bases -Files <files directory>
#   powershell.exe -NoProfile -File <this file> -Test Read_the_runs -Files <files directory>
# The filter names the explicit fixture's test alone, so NUnit runs it. The analyzers' warnings are
# not errors here: the fixture is a measurement and not product code.
param([Parameter(Mandatory)] [string] $Test, [Parameter(Mandatory)] [string] $Files)
$env:KPG_K2A_FILES = $Files
$filter = 'FullyQualifiedName=KeePassGate.Host.Tests.K2aStoreFilesTests.' + $Test
dotnet test tests\KeePassGate.Host.Tests --nologo -p:TreatWarningsAsErrors=false --filter $filter --logger 'console;verbosity=normal'
exit $LASTEXITCODE
