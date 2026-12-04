// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Linq;

using MonoDevelop.MSBuild.Evaluation;
using MonoDevelop.MSBuild.Language;
using MonoDevelop.MSBuild.Language.Expressions;
using MonoDevelop.MSBuild.Schema;

using NUnit.Framework;

namespace MonoDevelop.MSBuild.Tests.Analyzers;

/// <summary>
/// Valid constructs from real projects that were reported as errors or warnings
/// </summary>
[TestFixture]
class FalsePositiveTests : MSBuildDocumentTest
{
	static string[] GetDiagnosticIds (string source, MSBuildRootDocument previousDocument = null)
		=> ParseDocumentWithDiagnostics (source, includeCoreDiagnostics: true, previousDocument: previousDocument)
			.Diagnostics.Select (d => d.Descriptor.Id)
			.Where (id => id != CoreDiagnostics.NoTargets_Id)
			.ToArray ();

	[TestCase ("$(TargetFramework) == net472")]
	[TestCase (" $(Configuration)==Debug")]
	[TestCase ("Debug == $(Configuration)")]
	[TestCase ("$(Configuration) == Debug And $(Platform) != x64")]
	[TestCase ("$(Configuration) == 'Debug' Or Exists('foo')")]
	[TestCase ("Exists(@(Compile->'%(FullPath)'))")]
	[TestCase ("! Exists('foo')")]
	public void ValidCondition (string condition)
		=> Assert.That (ExpressionParser.ParseCondition (condition).WithAllDescendants ().OfType<ExpressionError> (), Is.Empty);

	[TestCase ("!")]
	[TestCase ("$(Configuration) ==")]
	[TestCase ("'a' == 'b')")]
	public void InvalidCondition (string condition)
	{
		string source = $"<Project><PropertyGroup Condition=\"{condition}\" /></Project>";
		var diagnostics = ParseDocumentWithDiagnostics (source, includeCoreDiagnostics: true).Diagnostics;
		Assert.That (diagnostics.Select (d => d.Descriptor.Id), Has.None.EqualTo (CoreDiagnostics.InternalError_Id));
		Assert.That (diagnostics.Where (d => d.Span.Start >= source.IndexOf (condition)), Is.Not.Empty);
	}

	[TestCase ("$([MSBuild]::GetDirectoryNameOfFileAbove($(MSBuildThisFileDirectory).., Directory.Build.props))")]
	[TestCase ("$([System.IO.Path]::Combine($(Foo)\\bar, 'baz'))")]
	[TestCase ("$([MSBuild]::NormalizePath(..\\foo))")]
	public void UnquotedFunctionArguments (string expression)
		=> Assert.That (ExpressionParser.Parse (expression).WithAllDescendants ().OfType<ExpressionError> (), Is.Empty);

	[Test]
	public void ErrorWithPlaceholderInTitle ()
	{
		var document = ParseDocumentWithDiagnostics ("<Project><PropertyGroup Condition=\"Foo\" /></Project>", includeCoreDiagnostics: true);
		Assert.That (document.Diagnostics.Select (d => d.GetFormattedMessageWithTitle ()), Has.Some.EqualTo ("Expecting `(`"));
	}

	[TestCase ("net10.0", FrameworkNameValidationResult.OK)]
	[TestCase ("net11.0-windows", FrameworkNameValidationResult.OK)]
	[TestCase ("net12.0", FrameworkNameValidationResult.OK)]
	[TestCase ("net9.0-browser", FrameworkNameValidationResult.OK)]
	[TestCase ("net404.0", FrameworkNameValidationResult.UnknownVersion)]
	[TestCase ("net10.0-fridge", FrameworkNameValidationResult.UnknownPlatform)]
	public void RecentFrameworks (string name, object expected)
		=> Assert.AreEqual (expected, FrameworkInfoProvider.Instance.ValidateFrameworkShortName (name, out _, out _, out _, out _, out _));

	[Test]
	public void DeprecatedFrameworkHasNoPlatform ()
	{
		var framework = FrameworkInfoProvider.Instance.GetFrameworksWithShortNames ().Single (f => f.Name == "win8");
		Assert.IsFalse (framework.Reference.HasPlatform);
		Assert.IsTrue (framework.IsDeprecated (out _));
	}

	[Test]
	public void FrameworkIsNotDuplicatedByReparse ()
	{
		static string Source (string framework) => $"<Project><PropertyGroup><TargetFramework>{framework}</TargetFramework></PropertyGroup></Project>";

		var first = ParseDocument (Source ("net8.0"));
		var second = ParseDocument (Source ("net10.0"), previousDocument: first);

		Assert.AreEqual (1, second.Frameworks.Count);
		Assert.AreEqual ("net10.0", second.Frameworks[0].GetShortFolderName ());
	}

	[Test]
	public void FrameworkIsRecoveredFromPreviousDocument ()
	{
		var first = ParseDocument ("<Project><PropertyGroup><TargetFrameworks>net8.0;net472</TargetFrameworks></PropertyGroup></Project>");
		Assert.AreEqual (2, first.Frameworks.Count, "first document");
		var second = ParseDocument ("<Project></Project>", previousDocument: first);
		Assert.AreEqual (2, second.Frameworks.Count, "second document");
	}

	[Test]
	public void TextBeforePropertyFunctionIsEvaluated ()
	{
		var context = new TestEvaluationContext { { "Foo", "one" } };
		Assert.AreEqual (
			new[] { "one-a.b" },
			context.EvaluateWithPermutation ("$(Foo)-$([System.IO.Path]::GetFileName('c/a.b'))").ToArray ());
	}

	[Test]
	public void UndefinedPropertyIsEmptyFunctionArgument ()
	{
		var context = new TestEvaluationContext ();
		Assert.AreEqual ("foo", context.Evaluate ("$([System.IO.Path]::Combine('$(Undefined)', 'foo'))").EscapedValue);
		Assert.AreEqual ("", context.Evaluate ("$([MSBuild]::NormalizePath('$(Undefined)'))").EscapedValue);
	}

	[Test]
	public void EmptyMetadataAttributeAndFreeText ()
	{
		var ids = GetDiagnosticIds (
			"<Project><ItemGroup Label=\"one; two\"><None Include=\"foo.txt\" Pack=\"true\" PackagePath=\"\" /></ItemGroup></Project>");
		Assert.That (ids, Has.None.EqualTo (CoreDiagnostics.AttributeEmpty_Id));
		Assert.That (ids, Has.None.EqualTo (CoreDiagnostics.UnexpectedList_Id));
	}
}
