// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

#if NETCOREAPP
#nullable enable
#endif

using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using MonoDevelop.MSBuild.Evaluation;
using MonoDevelop.MSBuild.Language.Expressions;
using MonoDevelop.MSBuild.Schema;

using NuGet.Frameworks;

namespace MonoDevelop.MSBuild.Language
{
	class PropertyValueCollector : IEnumerable<KeyValuePair<string, List<EvaluatedValue>>>
	{
		readonly Dictionary<string, List<EvaluatedValue>?> props = new (StringComparer.OrdinalIgnoreCase);

		// all values in the order in which they were collected
		readonly List<(string name, EvaluatedValue value)> collectedValues = [];

		static readonly HashSet<string> targetFrameworkProperties = new (StringComparer.OrdinalIgnoreCase) {
			"TargetFramework",
			"TargetFrameworks",
			"_ShortFrameworkVersion",
			"_ShortFrameworkIdentifier",
			"TargetFrameworkIdentifier",
			"TargetFrameworkVersion",
			"TargetFrameworkProfile",
			"TargetFrameworkMoniker"
		};

		public PropertyValueCollector (bool collectTargetFrameworks)
		{
			if (collectTargetFrameworks) {
				foreach (var name in targetFrameworkProperties) {
					Mark (name);
				}

				//HACK hardcode these, the values are used in imports of the file that defines them
				//so the automatic simple marking doesn't work
				//TODO move this to a the buildschema?
				//TODO set MicrosoftNETBuildTasksTFM to net46?
				Mark ("MicrosoftNETBuildTasksDirectoryRoot");
				Mark ("MicrosoftNETBuildTasksTFM");
				Mark ("MicrosoftNETBuildTasksDirectory");
				Mark ("MicrosoftNETBuildExtensionsTasksAssembly");
				Mark ("MicrosoftNETBuildTasksAssembly");

				// this is needed for PackageReference-provided imports to load from the global cache
				Mark ("NuGetPackageRoot");
			}
		}

		// TODO: make this smarter. should avoid collecting same value twice, and outright replace values when the new value is not conditioned in any way.
		public void Collect (IMSBuildEvaluationContext fileEvaluationContext, string name, ExpressionNode? value)
		{
			if (value == null) {
				return;
			}

			const bool collectAll = false;

			if (props.TryGetValue (name, out List<EvaluatedValue>? values) || collectAll) {

				var combinedContext = new MSBuildCollectedValuesEvaluationContext (fileEvaluationContext, this);

				if (values == null) {
					props [name] = values = [];
				}

				foreach (var val in combinedContext.EvaluateWithPermutation (value).ToList ()) {
					if (!string.IsNullOrEmpty (val)) {
						var evaluatedValue = new EvaluatedValue (val);
						values.Add (evaluatedValue);
						collectedValues.Add ((name, evaluatedValue));
					}
				}
			}
		}

		public int CollectedValueCount => collectedValues.Count;

		/// <summary>
		/// Gets the values that were collected since <see cref="CollectedValueCount"/> had the specified value
		/// </summary>
		public (string name, EvaluatedValue value)[] GetCollectedValues (int startIndex) => collectedValues.Skip (startIndex).ToArray ();

		/// <summary>
		/// Adds the values that were collected from a file that is not being parsed again. This does not include
		/// the target framework, as its value in the imported files depends on the project, which may have changed.
		/// </summary>
		public void AddCollectedValues ((string name, EvaluatedValue value)[] previousValues)
		{
			foreach (var (name, value) in previousValues) {
				if (targetFrameworkProperties.Contains (name)) {
					continue;
				}
				if (!props.TryGetValue (name, out var values) || values is null) {
					props[name] = values = [];
				}
				values.Add (value);
				collectedValues.Add ((name, value));
			}
		}

		public void Mark (string? name)
		{
			if (name == null)
				return;

			if (!props.ContainsKey (name)) {
				props [name] = null;
			}
		}

		public bool IsMarked (string? name) => name is not null && props.ContainsKey (name);

		public IEnumerator<KeyValuePair<string, List<EvaluatedValue>>> GetEnumerator () => props.GetEnumerator ();

		IEnumerator IEnumerable.GetEnumerator () => props.GetEnumerator ();

		internal bool TryGetValues (string name, [NotNullWhen (true)] out List<EvaluatedValue>? values)
		{
			return props.TryGetValue (name, out values) && values != null && values.Count > 0;
		}

		public List<NuGetFramework> GetFrameworks ()
		{
			var list = new List<NuGetFramework> ();

			void CaptureFramework (string fxStr)
			{
				var fx = NuGetFramework.ParseFolder (fxStr.Trim ());
				if (fx != null && fx.IsSpecificFramework && !list.Contains (fx)) {
					list.Add (fx);
				}
			}

			if (TryGetValues ("TargetFrameworks", out List<EvaluatedValue>? multiFxList)) {
				foreach (var multiFxExpr in multiFxList) {
					if (multiFxExpr.EscapedValue is string fxStr) {
						foreach (var fxExpr in fxStr.Split (';')) {
							CaptureFramework (fxExpr);
						}
					}
				}
				if (list.Count > 0) {
					return list;
				}
			}

			if (TryGetValues ("TargetFramework", out List<EvaluatedValue>? fxList)) {
				foreach (var fxExpr in fxList) {
					if (fxExpr.EscapedValue is string fxStr) {
						CaptureFramework (fxStr);
					}
				}
				if (list.Count > 0) {
					return list;
				}
			}

			if (TryGetValues ("TargetFrameworkIdentifier", out List<EvaluatedValue>? idList) && TryGetValues ("TargetFrameworkVersion", out List<EvaluatedValue>? versionList)) {
				var id = idList.Select (v => v.EscapedValue?.Trim ()).FirstOrDefault (v => !string.IsNullOrEmpty (v));
				var version = versionList.Select (v => {
					string? s = v.Unescape();
					if (s is null) {
						return null;
					}
					if (Version.TryParse (s.Trim ().TrimStart ('v', 'V'), out Version? parsed)) {
						return parsed;
					}
					return null;
				}).FirstOrDefault (v => v != null);

				// the .NET SDK uses the placeholder identifier `_` when there is no target framework
				if (version != null && !string.IsNullOrEmpty (id) && FrameworkInfoProvider.Instance.IsKnownFrameworkIdentifier (id)) {
					if (TryGetValues ("TargetFrameworkProfile", out List<EvaluatedValue>? profileList)) {
						var profile = profileList[0].EscapedValue;
						list.Add (new NuGetFramework (id, version, profile));
						return list;
					}
					list.Add (new NuGetFramework (id, version, null));
					return list;
				}
			}

			return list;
		}
	}
}