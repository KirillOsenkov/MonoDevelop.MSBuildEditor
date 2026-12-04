// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#nullable enable

using System.Linq;
using System.Threading.Tasks;

using MonoDevelop.MSBuild.Analyzers;
using MonoDevelop.MSBuild.Editor.CodeFixes;

using NUnit.Framework;

namespace MonoDevelop.MSBuild.Tests.Editor.CodeFixes;

[TestFixture]
class RemoveAndRenameCodeFixTests : MSBuildEditorTest
{
	[TestCase ("\n    <MSBuildAll|Projects>a</MSBuildAllProjects>\n    <Foo>b</Foo>", "\n    <Foo>b</Foo>")]
	[TestCase ("\n    <Foo>b</Foo>\n    <MSBuildAll|Projects>a</MSBuildAllProjects>", "\n    <Foo>b</Foo>")]
	public Task RemoveMSBuildAllProjects (string before, string after)
		=> this.TestCodeFix<DoNotAssignMSBuildAllProjectsAnalyzer, RemoveMSBuildAllProjectsAssignmentFixProvider> (
			$"<Project>\n  <PropertyGroup>{before}\n  </PropertyGroup>\n</Project>\n",
			"Remove redundant assignment of 'MSBuildAllProjects'",
			1,
			$"<Project>\n  <PropertyGroup>{after}\n  </PropertyGroup>\n</Project>\n"
		);

	[TestCase ("<PropertyGroup><Foo>$(MSBuildProjectFullPa|)</Foo></PropertyGroup>", "MSBuildProjectFullPath", true)]
	[TestCase ("<PropertyGroup><MSBuildProjectFullPa|>a</MSBuildProjectFullPa></PropertyGroup>", "MSBuildProjectFullPath", false)]
	[TestCase ("<ItemGroup><Foo Include='a' /></ItemGroup><Target Name='A'><Message Text='%(Foo.Filenam|)' /></Target>", "Filename", true)]
	public async Task ReadOnlyNamesAreOnlySuggestedForReads (string content, string name, bool isSuggested)
	{
		await Catalog.JoinableTaskContext.Factory.SwitchToMainThreadAsync ();

		var textView = this.CreateTextViewWithSelection ($"<Project>{content}</Project>", '|', allowZeroWidthSingleMarker: true);
		var context = await this.GetCodeActions (
			[], [new ChangeMisspelledNameFixProvider ()],
			textView, textView.Selection.SelectedSpans.Single (),
			includeCoreDiagnostics: true);

		Assert.AreEqual (isSuggested, context.CodeActions?.Any (a => a.Title.EndsWith ($"to '{name}'")) ?? false);
	}
}
