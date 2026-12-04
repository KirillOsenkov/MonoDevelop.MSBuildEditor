// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#nullable enable

using System.Linq;
using System.Threading.Tasks;

using MonoDevelop.MSBuild.Editor.Refactorings;

using NUnit.Framework;

namespace MonoDevelop.MSBuild.Tests.Editor.Refactorings;

[TestFixture]
class GroupAndMetadataRefactoringTests : MSBuildEditorTest
{
	[Test]
	public async Task SplitGroupKeepsCondition ()
	{
		await Catalog.JoinableTaskContext.Factory.SwitchToMainThreadAsync ();

		var context = await this.GetRefactorings<SplitGroupRefactoringProvider> (
@"<Project>
  <PropertyGroup Label=""Release"" Condition=""'$(Configuration)' == 'Release'"">
    <Optimize>true</Optimize>
    <Debug|Type>none</DebugType>
  </PropertyGroup>
</Project>");

		await context.TextView.ApplyCodeAction (context.CodeActions!.Single ());

		Assert.AreEqual (
@"<Project>
  <PropertyGroup Label=""Release"" Condition=""'$(Configuration)' == 'Release'"">
    <Optimize>true</Optimize>
  </PropertyGroup>

  <PropertyGroup Condition=""'$(Configuration)' == 'Release'"">
    <DebugType>none</DebugType>
  </PropertyGroup>
</Project>".Replace ("\r", ""),
			context.TextBuffer.CurrentSnapshot.GetText ().Replace ("\r", ""));
	}

	[Test]
	public async Task SplitGroupIsNotOfferedIfTheFirstGroupChangesTheCondition ()
	{
		await Catalog.JoinableTaskContext.Factory.SwitchToMainThreadAsync ();

		var context = await this.GetRefactorings<SplitGroupRefactoringProvider> (
@"<Project>
  <PropertyGroup Condition=""'$(Foo)' == ''"">
    <Foo>a</Foo>
    <Ba|r>b</Bar>
  </PropertyGroup>
</Project>");

		Assert.That (context.CodeActions, Is.Null.Or.Empty);
	}

	[Test]
	public async Task SplitGroupIsNotOfferedIfTheFirstGroupChangesAnItemInTheCondition ()
	{
		await Catalog.JoinableTaskContext.Factory.SwitchToMainThreadAsync ();

		var context = await this.GetRefactorings<SplitGroupRefactoringProvider> (
@"<Project>
  <Target Name=""Collect"">
    <ItemGroup Condition=""'@(Foo)' == ''"">
      <Foo Include=""a"" />
      <Fo|o Include=""b"" />
    </ItemGroup>
  </Target>
</Project>");

		Assert.That (context.CodeActions, Is.Null.Or.Empty);
	}

	[TestCase (@"<Fo|o Include=""a"" Value=""b""><Value>c</Value></Foo>")]
	[TestCase (@"<Fo|o Include=""a""><Value>b</Value><Value>c</Value></Foo>")]
	public async Task MetadataAttributeIsNotOfferedIfItIsNotUnique (string item)
	{
		await Catalog.JoinableTaskContext.Factory.SwitchToMainThreadAsync ();

		var context = await this.GetRefactorings<UseAttributesForMetadataRefactoringProvider> ($"<Project><ItemGroup>{item}</ItemGroup></Project>");

		Assert.That (context.CodeActions, Is.Null.Or.Empty);
	}

	[Test]
	public async Task MetadataAttributeKeepsQuotes ()
	{
		await Catalog.JoinableTaskContext.Factory.SwitchToMainThreadAsync ();

		var context = await this.GetRefactorings<UseAttributesForMetadataRefactoringProvider> (
@"<Project>
  <ItemGroup>
    <Fo|o Include=""a""><Value>Say ""hello""</Value></Foo>
  </ItemGroup>
</Project>");

		await context.TextView.ApplyCodeAction (context.CodeActions!.Single ());

		StringAssert.Contains (@"<Foo Include=""a"" Value=""Say &quot;hello&quot;"" />", context.TextBuffer.CurrentSnapshot.GetText ());
	}
}
