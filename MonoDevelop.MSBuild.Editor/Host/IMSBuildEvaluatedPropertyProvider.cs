// Copyright (c) Microsoft. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Threading;
using System.Threading.Tasks;

namespace MonoDevelop.MSBuild.Editor.Host
{
	/// <summary>
	/// Optionally exported by hosts that have a project system, to provide the values of properties in loaded projects
	/// </summary>
	public interface IMSBuildEvaluatedPropertyProvider
	{
		/// <summary>
		/// Returns null if the file is not a loaded project or the property is not defined
		/// </summary>
		Task<MSBuildEvaluatedProperty> GetEvaluatedProperty (string projectFilePath, string propertyName, CancellationToken cancellationToken);
	}

	public class MSBuildEvaluatedProperty
	{
		public MSBuildEvaluatedProperty (string value, string targetFramework)
		{
			Value = value;
			TargetFramework = targetFramework;
		}

		public string Value { get; }

		/// <summary>
		/// The target framework that the project was evaluated for, or null if it has only one
		/// </summary>
		public string TargetFramework { get; }
	}
}
