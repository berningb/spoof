# Third-party notices

No project license has been selected. This file records the licenses of components that the packages redistribute. It is not a license for the Hardware Identity Lab source.

## Shipped components

`System.Management` 10.0.0 is copied into both packages. `System.CodeDom` 10.0.0 is copied into the self-contained package. The framework-dependent package uses `System.CodeDom` from the installed .NET 10 Windows Desktop Runtime and does not copy that DLL. Both packages use the MIT license, `https://licenses.nuget.org/MIT`.

Copyright (c) .NET Foundation and Contributors

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.

## Shipped only in the self-contained package

The self-contained package copies the win-x64 .NET runtime and Windows Desktop runtime that were installed with the SDK used to publish it. `dotnet-library-license.txt` is the Microsoft .NET Library license from that SDK. It permits distribution of that object code when the program adds significant primary functionality, downstream users receive terms that protect the runtime at least as much as that license, the program displays a valid copyright notice, Microsoft trademarks are not used to imply endorsement, and the notices inside the runtime are left unchanged.

`windowsdesktop-license.txt` is the MIT license from the Windows Desktop SDK component. Its copyright notice and permission notice must stay with substantial portions of that component.

A public redistribution still needs an approved project license and a copyright notice. Neither has been selected.

## Not shipped

The test projects use `Microsoft.NET.Test.Sdk` 17.14.1 (MIT), `xunit` 2.9.3 and `xunit.runner.visualstudio` 3.1.1 (Apache-2.0), and transitive test packages including `Newtonsoft.Json` 13.0.3 (MIT). Those packages are used to build and test. They are not copied into either distribution zip.
