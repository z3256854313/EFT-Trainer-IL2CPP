using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace EftTrainerDownloader;

internal sealed record DownloadProgress(long ReceivedBytes, long? TotalBytes)
{
	public int? Percent => TotalBytes is > 0
		? (int)Math.Clamp(ReceivedBytes * 100L / TotalBytes.Value, 0L, 100L)
		: null;
}

internal sealed record InstallResult(
	string Version,
	string Sha256,
	string InstallDirectory,
	string? BackupPath);

internal sealed class ReleaseInstaller
{
	internal const string RepositoryUrl = "https://github.com/z3256854313/EFT-Trainer-IL2CPP";
	internal const string LatestReleasePageUrl =
		"https://github.com/z3256854313/EFT-Trainer-IL2CPP/releases/latest";

	private const string PluginFileName = "TrainerIL2CPP.dll";
	private const string ManifestFileName = "release.json";
	private static readonly string[] EftProcessNames =
	[
		"EscapeFromTarkov",
		"SPT.Server",
		"SPT.Launcher"
	];

	private static readonly HttpClient HttpClient = CreateHttpClient();
	private static readonly HttpClient NoRedirectHttpClient = CreateNoRedirectHttpClient();
	private static readonly JsonSerializerOptions JsonOptions = new()
	{
		PropertyNameCaseInsensitive = true
	};

	public async Task<InstallResult> InstallLatestAsync(
		string eftRoot,
		IProgress<DownloadProgress>? progress = null,
		Action<string>? log = null,
		CancellationToken cancellationToken = default)
	{
		var normalizedRoot = ValidateEftRoot(eftRoot);
		EnsureGameClosed();
		LegacyRepairRecovery.TryRestore(normalizedRoot, log);
		var tempRoot = Path.Combine(
			Path.GetTempPath(),
			"EFT-Trainer-Downloader",
			Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(tempRoot);

		try
		{
			var packagePath = Path.Combine(tempRoot, "EFT-Trainer-Latest.zip");
			var eftVersion = GetEftVersion(normalizedRoot);
			log?.Invoke($"正在检查 GitHub 最新 Release：{LatestReleasePageUrl}");
			var latestRelease = await ResolveLatestReleaseAsync(cancellationToken);
			var packageName = $"EFT-Trainer-{eftVersion}.zip";
			var downloadUrl =
				$"{RepositoryUrl}/releases/download/{Uri.EscapeDataString(latestRelease.TagName)}/{packageName}";
			log?.Invoke($"检测到 EFT {eftVersion}，使用 Release {latestRelease.TagName} 的安装包 {packageName}。");
			await DownloadFileAsync(
				packagePath,
				downloadUrl,
				progress,
				cancellationToken);

			var extractPath = Path.Combine(tempRoot, "package");
			Directory.CreateDirectory(extractPath);
			log?.Invoke("下载完成，正在校验并解压安装包。");
			ExtractSafely(packagePath, extractPath);

			var manifestPath = Directory
				.EnumerateFiles(extractPath, ManifestFileName, SearchOption.AllDirectories)
				.FirstOrDefault()
				?? throw new InvalidDataException("安装包内缺少 release.json。");
			var manifest = JsonSerializer.Deserialize<ReleaseManifest>(
				await File.ReadAllTextAsync(manifestPath, cancellationToken),
				JsonOptions)
				?? throw new InvalidDataException("release.json 内容无效。");

			if (string.IsNullOrWhiteSpace(manifest.Version) ||
				string.IsNullOrWhiteSpace(manifest.Dll) ||
				string.IsNullOrWhiteSpace(manifest.DllSha256))
			{
				throw new InvalidDataException("release.json 缺少版本、DLL 文件名或 SHA-256。");
			}
			var hasServerMod =
				!string.IsNullOrWhiteSpace(manifest.ServerModDll) ||
				!string.IsNullOrWhiteSpace(manifest.ServerModSha256);
			if (hasServerMod &&
				(string.IsNullOrWhiteSpace(manifest.ServerModDll) ||
					string.IsNullOrWhiteSpace(manifest.ServerModSha256)))
			{
				throw new InvalidDataException(
					"release.json 的服务端模组文件名或 SHA-256 不完整。");
			}
			if (!string.IsNullOrWhiteSpace(manifest.EftVersion) &&
				!string.Equals(
					manifest.EftVersion,
					eftVersion,
					StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidDataException(
					$"安装包面向 EFT {manifest.EftVersion}，但当前游戏是 {eftVersion}。");
			}

			var manifestDirectory = Path.GetDirectoryName(manifestPath)
				?? throw new InvalidDataException("无法确定安装包目录。");
			var sourceDll = Path.GetFullPath(Path.Combine(manifestDirectory, manifest.Dll));
			if (!File.Exists(sourceDll))
				throw new FileNotFoundException("安装包内缺少插件 DLL。", sourceDll);

			var actualHash = await ComputeSha256Async(sourceDll, cancellationToken);
			if (!string.Equals(actualHash, manifest.DllSha256, StringComparison.OrdinalIgnoreCase))
			{
				throw new InvalidDataException(
					$"DLL 校验失败。期望 {manifest.DllSha256}，实际 {actualHash}。");
			}

			log?.Invoke($"版本 {manifest.Version} 校验通过：{actualHash}");
			var installDirectory = Path.Combine(
				normalizedRoot,
				"BepInEx",
				"plugins",
				"TrainerIL2CPP");
			Directory.CreateDirectory(installDirectory);

			var targetDll = Path.Combine(installDirectory, PluginFileName);
			var tempDll = Path.Combine(
				installDirectory,
				$"{PluginFileName}.new-{Guid.NewGuid():N}");
			var backupPath = File.Exists(targetDll)
				? Path.Combine(
					installDirectory,
					$"{PluginFileName}.bak-{DateTime.Now:yyyyMMdd-HHmmss}")
				: null;

			File.Copy(sourceDll, tempDll, overwrite: true);
			try
			{
				if (backupPath != null)
				{
					if (File.Exists(backupPath))
						File.Delete(backupPath);
					File.Move(targetDll, backupPath);
					log?.Invoke($"已备份旧插件：{backupPath}");
				}

				File.Move(tempDll, targetDll);
			}
			catch
			{
				if (File.Exists(tempDll))
					File.Delete(tempDll);
				if (backupPath != null && File.Exists(backupPath) && !File.Exists(targetDll))
					File.Move(backupPath, targetDll);
				throw;
			}

			log?.Invoke($"已安装到：{targetDll}");

			string? sourceServerDll = null;
			if (hasServerMod)
			{
				sourceServerDll = Path.GetFullPath(
					Path.Combine(manifestDirectory, manifest.ServerModDll!));
				if (!sourceServerDll.StartsWith(
						Path.GetFullPath(manifestDirectory)
							.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
							+ Path.DirectorySeparatorChar,
						StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidDataException(
						"release.json 的服务端模组路径非法。");
				}
				if (!File.Exists(sourceServerDll))
				{
					throw new FileNotFoundException(
						"安装包内缺少服务端模组 DLL。",
						sourceServerDll);
				}

				var serverHash = await ComputeSha256Async(
					sourceServerDll,
					cancellationToken);
				if (!string.Equals(
					serverHash,
					manifest.ServerModSha256,
					StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidDataException(
						$"服务端模组校验失败。期望 {manifest.ServerModSha256}，实际 {serverHash}。");
				}

				var sptRuntime = Path.Combine(normalizedRoot, "SPT_Runtime");
				if (!Directory.Exists(sptRuntime))
				{
					throw new DirectoryNotFoundException(
						"找不到 SPT_Runtime，无法安装服务端维修模组。");
				}

				var serverModDirectory = Path.Combine(
					sptRuntime,
					"user",
					"mods",
					"EFT-Trainer-Repair");
				Directory.CreateDirectory(serverModDirectory);
				var targetServerDll = Path.Combine(
					serverModDirectory,
					Path.GetFileName(sourceServerDll));
				var tempServerDll = targetServerDll +
					$".new-{Guid.NewGuid():N}";
				var serverBackupPath = File.Exists(targetServerDll)
					? targetServerDll +
						$".bak-{DateTime.Now:yyyyMMdd-HHmmss}"
					: null;
				File.Copy(sourceServerDll, tempServerDll, overwrite: true);
				try
				{
					if (serverBackupPath != null)
					{
						if (File.Exists(serverBackupPath))
							File.Delete(serverBackupPath);
						File.Move(targetServerDll, serverBackupPath);
						log?.Invoke($"已备份旧服务端模组：{serverBackupPath}");
					}

					File.Move(tempServerDll, targetServerDll);
				}
				catch
				{
					if (File.Exists(tempServerDll))
						File.Delete(tempServerDll);
					if (serverBackupPath != null &&
						File.Exists(serverBackupPath) &&
						!File.Exists(targetServerDll))
					{
						File.Move(serverBackupPath, targetServerDll);
					}
					throw;
				}

				log?.Invoke($"已安装服务端模组：{targetServerDll}");
			}

			return new InstallResult(manifest.Version, actualHash, installDirectory, backupPath);
		}
		finally
		{
			try
			{
				if (Directory.Exists(tempRoot))
					Directory.Delete(tempRoot, recursive: true);
			}
			catch
			{
				// A locked antivirus scan must not hide the real install result.
			}
		}
	}

	public static string? TryAutoDetectEftRoot()
	{
		var candidates = new List<string>();
		foreach (var drive in DriveInfo.GetDrives())
		{
			if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
				continue;

			var driveRoot = drive.RootDirectory.FullName;
			candidates.Add(Path.Combine(driveRoot, "EFT"));
			candidates.Add(Path.Combine(driveRoot, "EscapeFromTarkov"));
			candidates.Add(Path.Combine(driveRoot, "SPT"));
		}

		candidates.Add(Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
			"EscapeFromTarkov"));
		candidates.Add(Path.Combine(
			Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
			"EscapeFromTarkov"));

		var normalizedCandidates = candidates
			.Select(TryNormalizePath)
			.Where(path => path != null)
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Cast<string>();
		foreach (var candidate in normalizedCandidates)
		{
			try
			{
				ValidateEftRoot(candidate);
				return candidate;
			}
			catch
			{
				// Keep looking for an installation that completed its first BepInEx run.
			}
		}

		return null;
	}

	public static string ValidateEftRoot(string eftRoot)
	{
		if (string.IsNullOrWhiteSpace(eftRoot))
			throw new DirectoryNotFoundException("请选择 EFT / SPT 根目录。");

		var normalizedRoot = TryNormalizePath(eftRoot)
			?? throw new DirectoryNotFoundException($"目录不存在：{eftRoot}");
		if (!File.Exists(Path.Combine(normalizedRoot, "EscapeFromTarkov.exe")))
			throw new DirectoryNotFoundException("所选目录中没有 EscapeFromTarkov.exe。");
		if (!Directory.Exists(Path.Combine(normalizedRoot, "BepInEx")))
			throw new DirectoryNotFoundException("所选目录中缺少 BepInEx。请先安装兼容的 BepInEx IL2CPP。");
		if (!File.Exists(Path.Combine(
			normalizedRoot,
			"BepInEx",
			"core",
			"BepInEx.Unity.IL2CPP.dll")))
		{
			throw new DirectoryNotFoundException(
				"所选目录不是完整的 BepInEx IL2CPP 环境，缺少 BepInEx\\core\\BepInEx.Unity.IL2CPP.dll。");
		}
		if (!File.Exists(Path.Combine(
			normalizedRoot,
			"BepInEx",
			"interop",
			"Assembly-CSharp.dll")))
		{
			throw new InvalidOperationException(
				"尚未检测到首次运行生成的 BepInEx Interop。请先通过 SPT 启动器进入一次游戏，正常退出游戏、服务端和启动器后再运行本下载器。");
		}

		return normalizedRoot;
	}

	public static string GetEftVersion(string eftRoot)
	{
		var executable = Path.Combine(eftRoot, "EscapeFromTarkov.exe");
		var rawVersion = FileVersionInfo.GetVersionInfo(executable).FileVersion?.Trim();
		if (!Version.TryParse(rawVersion, out var version))
		{
			throw new InvalidDataException(
				$"无法读取 EscapeFromTarkov.exe 的文件版本：{rawVersion ?? "(empty)"}");
		}

		return version.ToString(4);
	}

	public static void EnsureGameClosed()
	{
		var running = new List<string>();
		foreach (var processName in EftProcessNames)
		{
			var processes = Process.GetProcessesByName(processName);
			if (processes.Length == 0)
				continue;

			running.Add(processName + ".exe");
			foreach (var process in processes)
				process.Dispose();
		}

		if (running.Count > 0)
		{
			throw new InvalidOperationException(
				$"检测到以下进程仍在运行：{string.Join("、", running.Distinct(StringComparer.OrdinalIgnoreCase))}。" +
				"请先完全退出游戏、SPT 服务端和启动器，然后重新运行下载器。");
		}
	}

	private static async Task DownloadFileAsync(
		string destinationPath,
		string downloadUrl,
		IProgress<DownloadProgress>? progress,
		CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(HttpMethod.Get, downloadUrl);
		request.Headers.CacheControl = new()
		{
			NoCache = true
		};
		request.Headers.Accept.ParseAdd("application/octet-stream");
		using var response = await HttpClient.SendAsync(
			request,
			HttpCompletionOption.ResponseHeadersRead,
			cancellationToken);
		if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
		{
			throw new InvalidOperationException(
				$"GitHub Release 中没有当前游戏版本对应的安装包：{downloadUrl}");
		}
		response.EnsureSuccessStatusCode();

		var totalBytes = response.Content.Headers.ContentLength;
		await using var source = await response.Content.ReadAsStreamAsync(cancellationToken);
		await using var destination = new FileStream(
			destinationPath,
			FileMode.Create,
			FileAccess.Write,
			FileShare.None,
			81920,
			useAsync: true);

		var buffer = new byte[81920];
		long receivedBytes = 0;
		int read;
		while ((read = await source.ReadAsync(buffer, cancellationToken)) > 0)
		{
			await destination.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
			receivedBytes += read;
			progress?.Report(new DownloadProgress(receivedBytes, totalBytes));
		}
	}

	private static async Task<LatestRelease> ResolveLatestReleaseAsync(
		CancellationToken cancellationToken)
	{
		var cacheBuster = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
		var requestUrl = $"{LatestReleasePageUrl}?cacheBust={cacheBuster}";
		using var request = new HttpRequestMessage(HttpMethod.Get, requestUrl);
		request.Headers.CacheControl = new()
		{
			NoCache = true
		};
		request.Headers.Accept.ParseAdd("text/html");

		using var response = await NoRedirectHttpClient.SendAsync(
			request,
			HttpCompletionOption.ResponseHeadersRead,
			cancellationToken);
		if ((int)response.StatusCode is < 300 or >= 400)
			response.EnsureSuccessStatusCode();

		var location = response.Headers.Location
			?? throw new InvalidDataException("GitHub 最新 Release 响应缺少重定向地址。");
		var tagName = location.AbsolutePath
			.TrimEnd('/')
			.Split('/', StringSplitOptions.RemoveEmptyEntries)
			.LastOrDefault();
		if (string.IsNullOrWhiteSpace(tagName) ||
			!tagName.StartsWith('v'))
		{
			throw new InvalidDataException(
				$"无法从 GitHub 最新 Release 地址解析版本标签：{location}");
		}

		return new LatestRelease(tagName);
	}

	private static void ExtractSafely(string archivePath, string destinationDirectory)
	{
		var destinationRoot = Path.GetFullPath(destinationDirectory)
			.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
			+ Path.DirectorySeparatorChar;
		using var archive = ZipFile.OpenRead(archivePath);
		foreach (var entry in archive.Entries)
		{
			var destination = Path.GetFullPath(
				Path.Combine(destinationDirectory, entry.FullName));
			if (!destination.StartsWith(destinationRoot, StringComparison.OrdinalIgnoreCase))
				throw new InvalidDataException($"安装包包含非法路径：{entry.FullName}");
		}
		archive.ExtractToDirectory(destinationDirectory, overwriteFiles: true);
	}

	private static async Task<string> ComputeSha256Async(
		string filePath,
		CancellationToken cancellationToken)
	{
		await using var stream = new FileStream(
			filePath,
			FileMode.Open,
			FileAccess.Read,
			FileShare.Read,
			81920,
			useAsync: true);
		var hash = await SHA256.HashDataAsync(stream, cancellationToken);
		return Convert.ToHexString(hash);
	}

	private static string? TryNormalizePath(string? path)
	{
		if (string.IsNullOrWhiteSpace(path))
			return null;
		try
		{
			var fullPath = Path.GetFullPath(path.Trim().Trim('"'));
			return Directory.Exists(fullPath)
				? fullPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
				: null;
		}
		catch
		{
			return null;
		}
	}

	private static HttpClient CreateHttpClient()
	{
		var client = new HttpClient
		{
			Timeout = TimeSpan.FromMinutes(10)
		};
		client.DefaultRequestHeaders.UserAgent.ParseAdd(
			"EFT-Trainer-Downloader/1.3 (+https://github.com/z3256854313/EFT-Trainer-IL2CPP)");
		return client;
	}

	private static HttpClient CreateNoRedirectHttpClient()
	{
		var handler = new HttpClientHandler
		{
			AllowAutoRedirect = false
		};
		var client = new HttpClient(handler)
		{
			Timeout = TimeSpan.FromMinutes(2)
		};
		client.DefaultRequestHeaders.UserAgent.ParseAdd(
			"EFT-Trainer-Downloader/1.3 (+https://github.com/z3256854313/EFT-Trainer-IL2CPP)");
		return client;
	}

	private sealed record LatestRelease(string TagName);

	private sealed class ReleaseManifest
	{
		public string Version { get; init; } = string.Empty;
		public string? EftVersion { get; init; }
		public string Dll { get; init; } = string.Empty;
		public string DllSha256 { get; init; } = string.Empty;
		public string? ServerModDll { get; init; }
		public string? ServerModSha256 { get; init; }
	}
}
