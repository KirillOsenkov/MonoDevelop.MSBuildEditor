// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Diagnostics;

namespace MonoDevelop.MSBuild.Tests.Helpers;

/// <summary>
/// Turns a failed Debug.Assert into an exception. The default listener shows a dialog, which blocks the test run.
/// </summary>
public class FailOnAssertTraceListener : TraceListener
{
	public static void Install ()
	{
		Trace.Listeners.Clear ();
		Trace.Listeners.Add (new FailOnAssertTraceListener ());
	}

	public override void Fail (string message, string detailMessage) => throw new InvalidOperationException ($"Assertion failed: {message} {detailMessage}");

	public override void Fail (string message) => Fail (message, null);

	public override void Write (string message) { }

	public override void WriteLine (string message) { }
}
