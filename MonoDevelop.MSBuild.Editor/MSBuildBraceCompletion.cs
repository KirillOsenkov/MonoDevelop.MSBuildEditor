// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.Composition;
using Microsoft.VisualStudio.Text.BraceCompletion;
using Microsoft.VisualStudio.Utilities;

namespace MonoDevelop.MSBuild.Editor
{
	[Export (typeof (IBraceCompletionDefaultProvider))]
	[ContentType (MSBuildContentType.Name)]
	// there is no pair for <> because a > after the caret prevents </ from completing the closing tag,
	// and none for "" because XmlBraceCompletionCommandHandler inserts the quotes of attribute values
	[BracePair ('\'', '\'')]
	[BracePair ('(', ')')]
	[BracePair ('[', ']')]
	[BracePair ('{', '}')]
	class MSBuildBraceCompletionProvider : IBraceCompletionDefaultProvider
	{
	}
}
