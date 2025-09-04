dotnet pack -p:Version=$(git describe --tags --abbrev=0 | sed 's/^v//')
