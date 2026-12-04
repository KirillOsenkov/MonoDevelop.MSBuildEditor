// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System;
using System.Collections.Generic;
using System.Threading;

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion;
using Microsoft.VisualStudio.Language.Intellisense.AsyncCompletion.Data;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor.Commanding;
using Microsoft.VisualStudio.Threading;

using MonoDevelop.MSBuild.Language.Typesystem;
using MonoDevelop.Xml.Editor.Completion;

using TriggerState = MonoDevelop.MSBuild.Language.ExpressionCompletion.TriggerState;

namespace MonoDevelop.MSBuild.Editor.Completion;

partial class MSBuildCompletionCommitManager (ILogger logger, JoinableTaskContext joinableTaskContext, IEditorCommandHandlerServiceFactory commandServiceFactory)
	: AbstractCompletionCommitManager<TriggerState, MSBuildCommitItemKind> (logger, joinableTaskContext, commandServiceFactory)
{
	/// <summary>
	/// The completion source sets this session property to <c>true</c> if the value is a path
	/// </summary>
	public static readonly object IsPathSessionKey = new ();

	public override IEnumerable<char> PotentialCommitCharacters => allCommitChars;

	static readonly char[] commitChars = [' ', '(', ')', '.', '-', ';', '[', ']', '\n'];

	// characters after which the list of files and folders does not apply any more
	static readonly char[] pathDismissChars = ['\\', '/', ':', ';', '*', '?', '<', '$', '@', '%'];

	static readonly char[] allCommitChars = [.. commitChars, '\\', '/', ':', '*', '?', '<', '"', '\'', '$', '@', '%'];

	static bool IsPathSession (IAsyncCompletionSession session)
		=> session.Properties.TryGetProperty (IsPathSessionKey, out bool isPath) && isPath;

	// NOTE: must use the snapshot that was passed in. The current snapshot may already contain the commit char.
	static string GetTypedText (IAsyncCompletionSession session, ITextSnapshot snapshot)
		=> session.ApplicableToSpan.GetText (session.ApplicableToSpan.TextBuffer == snapshot.TextBuffer ? snapshot : session.ApplicableToSpan.TextBuffer.CurrentSnapshot);

	protected override bool IsDismissChar (TriggerState trigger, IAsyncCompletionSession session, CompletionItem item, ITextSnapshot snapshot, char typedChar)
	{
		// the quote ends the value, so the item must not be committed by the space that is typed next
		if (typedChar is '"' or '\'') {
			return GetTypedText (session, snapshot).Length > 0;
		}

		if (!IsPathSession (session) || Array.IndexOf (pathDismissChars, typedChar) < 0) {
			return false;
		}

		switch (typedChar) {
		// at the start of the value, these match the items for references
		case '$' or '@' or '%':
			return trigger == TriggerState.DirectorySeparator || GetTypedText (session, snapshot).Length > 0;
		// commits a folder, and triggers the list of the files and folders in it
		case '\\' or '/':
			return item is not null && !IsCommittableFolder (session, item, snapshot);
		default:
			return true;
		}
	}

	static bool IsCommittableFolder (IAsyncCompletionSession session, CompletionItem item, ITextSnapshot snapshot)
	{
		if (!item.Properties.TryGetProperty (typeof (FileOrFolderInfo), out FileOrFolderInfo info) || !info.IsFolder) {
			return false;
		}
		// a single period is a valid folder too, don't change it to two periods
		return GetTypedText (session, snapshot) is not ("" or ".");
	}

	protected override bool IsCommitCharForTriggerKind (TriggerState trigger, IAsyncCompletionSession session, ITextSnapshot snapshot, char typedChar)
	{
		// names of files and folders contain most of the commit chars, e.g. "My Project (1)\My.Project-1.csproj"
		if (IsPathSession (session)) {
			return typedChar switch {
				'\n' or '\\' or '/' => true,
				'(' => GetTypedText (session, snapshot) is "$" or "@" or "%",
				_ => false
			};
		}

		switch (trigger) {
		case TriggerState.Value:
			// Suppress committing on period and hyphen as some value completions may contain them (net10.0, win-x64) and we need to be able to match them w/o committing.
			if (typedChar is '.' or '-') {
				return false;
			}
			goto default;
		case TriggerState.PropertyFunctionClassName:
			// class names contain periods: typing System.IO.Path must not commit System.Byte at the first one
			return typedChar is ']' or '\n';
		default:
			return Array.IndexOf (commitChars, typedChar) > -1;
		}
	}

	protected override CommitResult TryCommitItemKind (MSBuildCommitItemKind itemKind, IAsyncCompletionSession session, ITextBuffer buffer, CompletionItem item, char typedChar, CancellationToken token)
	{
		switch (itemKind) {
		case MSBuildCommitItemKind.NewGuid:
			InsertGuid (session, buffer);
			return CommitResult.Handled;

		case MSBuildCommitItemKind.ItemReference:
		case MSBuildCommitItemKind.PropertyReference:
		case MSBuildCommitItemKind.MetadataReference:
			var str = item.InsertText;
			//avoid the double paren
			if (typedChar == '(') {
				str = str.Substring (0, str.Length - 1);
			}
			ReplaceApplicableToSpan (session, buffer, str);
			RetriggerCompletion (session.TextView);
			//TODO: insert overtypeable closing paren
			return CommitResult.Handled;
		default:
			throw new InvalidOperationException ($"Unhandled MSBuildCommitItemKind value '{itemKind}'");
		}
	}

	protected override CommitResult TryCommitItemWithoutKind (IAsyncCompletionSession session, ITextBuffer buffer, CompletionItem item, char typedChar, CancellationToken token)
	{
		var span = session.ApplicableToSpan.GetSpan (buffer.CurrentSnapshot);
		// the XML commit manager does not commit on a path separator
		if (!TryExtendSpanToWholeName (ref span, item.InsertText) && typedChar is not ('\\' or '/')) {
			return CommitResult.Unhandled;
		}

		ReplaceSpanAndMoveCaret (session, buffer, span, item.InsertText, item.InsertText.Length);
		return CommitResult.Handled;
	}

	static void InsertGuid (IAsyncCompletionSession session, ITextBuffer buffer)
		=> ReplaceApplicableToSpan (session, buffer, Guid.NewGuid ().ToString ("B").ToUpper ());
}
