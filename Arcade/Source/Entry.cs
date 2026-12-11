internal class Entry
{
	public bool ownedOnly { get; set; }

	public string id { get; set; }

	public string title { get; set; }

	public string originalTitle { get; set; }

	public string[] aliases { get; set; }

	public string genre { get; set; }

	public string series { get; set; }

	public int? seriesOrder { get; set; }

	public int? releaseYear { get; set; }

	public string[] tags { get; set; }

	public bool hidden { get; set; }

	public string contentKind { get; set; }

	public string system { get; set; }

	public string engine { get; set; }

	public string exe { get; set; }

	public string saveProfileIdentity { get; set; }

	public string workingDirectory { get; set; }

	public string[] args { get; set; }

	public string[] required { get; set; }

	public bool shared { get; set; }

	public string[] process { get; set; }

	public string note { get; set; }
}
