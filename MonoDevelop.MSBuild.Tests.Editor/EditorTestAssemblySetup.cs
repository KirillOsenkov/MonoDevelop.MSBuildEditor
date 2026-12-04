// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MonoDevelop.MSBuild.Tests.Helpers;

using NUnit.Framework;

// not in a namespace, so that it applies to the entire assembly
[SetUpFixture]
public class EditorTestAssemblySetup
{
	[OneTimeSetUp]
	public void SetUp () => FailOnAssertTraceListener.Install ();
}
