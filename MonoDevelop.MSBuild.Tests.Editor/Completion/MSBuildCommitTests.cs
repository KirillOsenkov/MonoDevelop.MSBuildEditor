// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading;
using System.Threading.Tasks;

using MonoDevelop.Xml.Editor.Tests.Extensions;

using NUnit.Framework;

namespace MonoDevelop.MSBuild.Tests.Editor.Completion
{
	[TestFixture]
	public class MSBuildCommitTests : MSBuildEditorTest
	{
		async Task TestTypeCommands (string filename, string before, string typeChars, string after, char caretMarker = '$')
		{
			//CommandServiceExtensions.EnableDebugTrace = true;
			//MSBuildCompletionSource.EnableDebugTrace = true;
			//try {
				await this.TestCommands (
					before,
					after,
					EditorAction.Type (typeChars),
					filename: filename,
					caretMarkerChar: caretMarker,
					initialize: async (tv) => {
						tv.Options.SetOptionValue ("BraceCompletion/Enabled", true);
						// ensure we have an initial parse before triggering completion
						await Catalog.MSBuildParserProvider.GetParser (tv.TextBuffer).GetOrProcessAsync (tv.TextBuffer.CurrentSnapshot, CancellationToken.None);
					}
				);
			//} finally {
			//	CommandServiceExtensions.EnableDebugTrace = false;
			//	MSBuildCompletionSource.EnableDebugTrace = false;
			//}
		}

		[Test]
		public Task CommitPropertyValue ()
			=> TestTypeCommands (
				"EagerElementTrigger.csproj",
				"<Project><PropertyGroup>$",
				"<Fo>Tr\n",
				"<Project><PropertyGroup><Foo>True$</Foo>"
			);

		[Test]
		public Task TypeAttributeWithQuoteAtEndOfLine ()
			=> TestTypeCommands (
				"Attribute.csproj",
				"<Project>\n  $\n</Project>\n",
				"<Import Project=\"",
				"<Project>\n  <Import Project=\"$\"\n</Project>\n"
			);

		[Test]
		public Task TypeAttributeAndValueAtEndOfLine ()
			=> TestTypeCommands (
				"Attribute.csproj",
				"<Project>\n  $\n</Project>\n",
				"<Import Project=\"foo\" />",
				"<Project>\n  <Import Project=\"foo\" />$\n</Project>\n"
			);

		// committing an item inserts the /> after the caret

		[Test]
		public Task TypeSelfClosingItem ()
			=> TestTypeCommands (
				"Item.csproj",
				"<Project>\n  <ItemGroup>\n    $\n  </ItemGroup>\n  <ItemGroup>\n    <Foo Include=\"a\" />\n  </ItemGroup>\n</Project>\n",
				"<Foo Include=\"b\" />",
				"<Project>\n  <ItemGroup>\n    <Foo Include=\"b\" />$\n  </ItemGroup>\n  <ItemGroup>\n    <Foo Include=\"a\" />\n  </ItemGroup>\n</Project>\n"
			);

		[Test]
		public Task TypeItemWithContent ()
			=> TestTypeCommands (
				"Item.csproj",
				"<Project>\n  <ItemGroup>\n    $\n  </ItemGroup>\n  <ItemGroup>\n    <Foo Include=\"a\" />\n  </ItemGroup>\n</Project>\n",
				"<Foo Include=\"b\">",
				"<Project>\n  <ItemGroup>\n    <Foo Include=\"b\">$</Foo>\n  </ItemGroup>\n  <ItemGroup>\n    <Foo Include=\"a\" />\n  </ItemGroup>\n</Project>\n"
			);

		// the closing quotes and parentheses are inserted after the caret

		[Test]
		public Task CommitPropertyReferenceInCondition ()
			=> TestTypeCommands (
				"Condition.csproj",
				"<Project>\n  <PropertyGroup>\n    <MyProperty>a</MyProperty>\n  </PropertyGroup>\n  <PropertyGroup |>\n  </PropertyGroup>\n</Project>\n",
				"Condition=\"'$(MyPr\n)' == 'b'",
				"<Project>\n  <PropertyGroup>\n    <MyProperty>a</MyProperty>\n  </PropertyGroup>\n  <PropertyGroup Condition=\"'$(MyProperty)' == 'b'|\">\n  </PropertyGroup>\n</Project>\n",
				caretMarker: '|'
			);

		[Test]
		public Task TypeClassNameWithPeriods ()
			=> TestTypeCommands (
				"Function.csproj",
				"<Project>\n  <PropertyGroup>\n    <Foo>|</Foo>\n  </PropertyGroup>\n</Project>\n",
				"$([System.IO.Path]::GetFileName('a'))",
				"<Project>\n  <PropertyGroup>\n    <Foo>$([System.IO.Path]::GetFileName('a'))|</Foo>\n  </PropertyGroup>\n</Project>\n",
				caretMarker: '|'
			);

		// the lists of files, folders and values must not change what is typed

		[TestCase ("..\\My Lib\\My Lib.csproj")]
		[TestCase ("../My Lib/My Lib.csproj")]
		[TestCase ("Custom.targets")]
		[TestCase ("data (1).txt")]
		[TestCase (".\\Custom.targets")]
		[TestCase ("..\\My.txt")]
		[TestCase ("$(MSBuildThisFileDirectory)Custom.targets")]
		[TestCase ("$(MSBuildThisFileDirectory)..\\My Lib\\My Lib.csproj")]
		[TestCase ("Custom.props;..\\My Lib\\*.csproj")]
		[TestCase ("C:\\Program Files (x86)\\a b\\c.dll")]
		[TestCase ("\\\\server\\share\\a.dll")]
		[TestCase ("https://example.com/a b/c.txt")]
		public Task TypePath (string path)
		{
			var filename = CreatePathTestDirectory (nameof (TypePath));
			return TestTypeCommands (
				filename,
				"<Project>\n  <ItemGroup>\n    <None Include=\"|\" />\n  </ItemGroup>\n</Project>\n",
				path + "\" Visible",
				$"<Project>\n  <ItemGroup>\n    <None Include=\"{path}\" Visible| />\n  </ItemGroup>\n</Project>\n",
				caretMarker: '|'
			);
		}

		[TestCase ("..\\My L\n\\My\n", "..\\My Lib\\My Lib.csproj")]
		[TestCase ("..\\My L\\My\n", "..\\My Lib\\My Lib.csproj")]
		[TestCase ("../My L/My\n", "../My Lib/My Lib.csproj")]
		[TestCase ("..\\My\\a\n", "..\\My\\a.txt")]
		[TestCase ("..\\My\\R\n", "..\\My\\R&amp;D.txt")]
		[TestCase ("$(MSBuildThisFileDirectory)Custom.t\n", "$(MSBuildThisFileDirectory)Custom.targets")]
		public Task CommitPath (string typed, string path)
		{
			var filename = CreatePathTestDirectory (nameof (CommitPath));
			return TestTypeCommands (
				filename,
				"<Project>\n  <ItemGroup>\n    <None Include=\"|\" />\n  </ItemGroup>\n</Project>\n",
				typed,
				$"<Project>\n  <ItemGroup>\n    <None Include=\"{path}|\" />\n  </ItemGroup>\n</Project>\n",
				caretMarker: '|'
			);
		}

		static string CreatePathTestDirectory (string name)
		{
			var directory = TestMSBuildFileSystem.Instance.AddTestDirectory (name);
			directory.AddDirectory ("My Lib").AddFiles ("My Lib.csproj");
			directory.AddDirectory ("My").AddFiles ("a.txt", "R&D.txt");
			var project = directory.AddDirectory ("App");
			project.AddFiles ("App.csproj", "Custom.props", "Custom.targets", "data (1).txt", "data.txt");
			return project.Combine ("App.csproj");
		}

		[TestCase ("RuntimeIdentifier", "win-x64")]
		[TestCase ("RuntimeIdentifiers", "win-x64;linux-arm64")]
		[TestCase ("TargetFrameworks", "net10.0-windows;net472")]
		public Task TypeValueWithHyphens (string property, string value)
			=> TestTypeCommands (
				"Value.csproj",
				$"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <{property}>|</{property}>\n  </PropertyGroup>\n</Project>\n",
				value + "<",
				$"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <{property}>{value}<|</{property}>\n  </PropertyGroup>\n</Project>\n",
				caretMarker: '|'
			);

		// committing an item in the middle of a name replaces the whole name

		[TestCase ("$(MyPr|operty)", "$(MyProperty|)")]
		[TestCase ("$(MyPr|operty.ToUpper())", "$(MyProperty|.ToUpper())")]
		[TestCase ("..\\My L|ib\\My Lib.csproj", "..\\My Lib|\\My Lib.csproj")]
		[TestCase ("data (|1).txt", "data (1).txt|")]
		public async Task CommitInMiddleOfName (string before, string after)
		{
			static string Wrap (string value) => $"<Project>\n  <PropertyGroup>\n    <MyProperty>a</MyProperty>\n    <FooFile>{value}</FooFile>\n  </PropertyGroup>\n</Project>\n";

			await this.TestCommands (
				Wrap (before),
				Wrap (after),
				[ EditorAction.InvokeCompletion, EditorAction.Enter ],
				filename: CreatePathTestDirectory (nameof (CommitInMiddleOfName)),
				caretMarkerChar: '|',
				initialize: async (tv) => {
					await Catalog.MSBuildParserProvider.GetParser (tv.TextBuffer).GetOrProcessAsync (tv.TextBuffer.CurrentSnapshot, CancellationToken.None);
				}
			);
		}

		// changing an existing item or attribute keeps the rest of the tag

		[TestCase ("<| Include=\"a\" />", "Foo\n", "<Foob| Include=\"a\" />")]
		[TestCase ("<|\n      Include=\"a\" />", "Foo\n", "<Foob|\n      Include=\"a\" />")]
		[TestCase ("<| />", "Foo\n", "<Foob| />")]
		[TestCase ("<|><Bar>a</Bar></Foob>", "Foo\n", "<Foob|><Bar>a</Bar></Foob>")]
		[TestCase ("|", "<Foo\n", "<Foob|/>")]
		[TestCase ("<Foob |=\"a\" />", "Incl=", "<Foob Include=|\"a\" />")]
		[TestCase ("<Foob |=\"a\" />", "Incl=\"", "<Foob Include=\"|a\" />")]
		[TestCase ("<Foob |='a' />", "Incl='", "<Foob Include='|a' />")]
		[TestCase ("<Foob |=\"a\" />", "Incl\n", "<Foob Include|=\"a\" />")]
		public Task ChangeExistingItem (string before, string typed, string after)
		{
			static string Wrap (string item) => $"<Project>\n  <ItemGroup>\n    <Foob Include=\"x\" />\n    {item}\n  </ItemGroup>\n</Project>\n";
			return TestTypeCommands ("Item.csproj", Wrap (before), typed, Wrap (after), caretMarker: '|');
		}

		[TestCase ("../My Lib/|.csproj", "M\n", "../My Lib/My Lib.csproj|")]
		[TestCase ("../My Lib/|.txt", "M\n", "../My Lib/My Lib.csproj|.txt")]
		public Task CommitBeforeExistingExtension (string before, string typed, string after)
		{
			static string Wrap (string path) => $"<Project>\n  <ItemGroup>\n    <None Include=\"{path}\" />\n  </ItemGroup>\n</Project>\n";
			return TestTypeCommands (CreatePathTestDirectory (nameof (CommitBeforeExistingExtension)), Wrap (before), typed, Wrap (after), caretMarker: '|');
		}

		[TestCase ("<None Include='|' />", "<None Include='What%27s New.md|' />")]
		[TestCase ("<None Include=\"|\" />", "<None Include=\"What's New.md|\" />")]
		[TestCase ("<None Include=\"a\" Condition=\"Exists('|')\" />", "<None Include=\"a\" Condition=\"Exists('What%27s New.md|')\" />")]
		public Task CommitPathWithApostrophe (string before, string after)
		{
			var directory = TestMSBuildFileSystem.Instance.AddTestDirectory (nameof (CommitPathWithApostrophe));
			directory.AddFiles ("What's New.md", "a.txt");
			static string Wrap (string item) => $"<Project>\n  <ItemGroup>\n    {item}\n  </ItemGroup>\n</Project>\n";
			return TestTypeCommands (directory.Combine ("App.csproj"), Wrap (before), "Wh\n", Wrap (after), caretMarker: '|');
		}

		[Test]
		public Task CommitAfterExistingSeparator ()
			=> TestTypeCommands (
				CreatePathTestDirectory (nameof (CommitAfterExistingSeparator)),
				"<Project>\n  <ItemGroup>\n    <None Include=\"../My Lib/|\" />\n  </ItemGroup>\n</Project>\n",
				"M\n",
				"<Project>\n  <ItemGroup>\n    <None Include=\"../My Lib/My Lib.csproj|\" />\n  </ItemGroup>\n</Project>\n",
				caretMarker: '|'
			);

		// typing the end of an existing start tag does not insert another closing tag

		[TestCase ("<Foo|bar</Foo>", "<Foo>|bar</Foo>")]
		[TestCase ("<Foo|>bar</Foo>", "<Foo>|bar</Foo>")]
		[TestCase ("<Foo|", "<Foo>|</Foo>")]
		public Task TypeEndOfStartTag (string before, string after)
			=> TestTypeCommands (
				"Tag.csproj",
				$"<Project>\n  <PropertyGroup>\n    {before}\n  </PropertyGroup>\n</Project>\n",
				">",
				$"<Project>\n  <PropertyGroup>\n    {after}\n  </PropertyGroup>\n</Project>\n",
				caretMarker: '|'
			);

		[Test]
		public Task TypeStartTagInElementWithSameName ()
			=> TestTypeCommands (
				"Tag.csproj",
				"<Project>\n  <Foo>\n    <Foo|\n  </Foo>\n</Project>\n",
				">",
				"<Project>\n  <Foo>\n    <Foo>|</Foo>\n  </Foo>\n</Project>\n",
				caretMarker: '|'
			);

		// typing </ inserts the entire closing tag, and typing its name after that does not insert the name again

		[Test]
		public Task CommitClosingTagAtEof ()
			=> TestTypeCommands (
				"ClosingTag.csproj",
				"<Project>\n  <PropertyGroup>\n    <foo>hello</foo>\n  $",
				"</Prop",
				"<Project>\n  <PropertyGroup>\n    <foo>hello</foo>\n  </PropertyGroup>$"
			);

		[Test]
		public Task CommitClosingTag ()
			=> TestTypeCommands (
				"ClosingTag.csproj",
				"<Project>\n  <PropertyGroup>\n    <foo>hello</foo>\n  $\n</Project>\n",
				"</Prop",
				"<Project>\n  <PropertyGroup>\n    <foo>hello</foo>\n  </PropertyGroup>$\n</Project>\n"
			);
	}
}
