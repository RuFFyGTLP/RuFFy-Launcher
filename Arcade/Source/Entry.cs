internal class Entry
{
	public bool ownedOnly { get; set; }

	public string id { get; set; }

	public string title { get; set; }

	public string system { get; set; }

	public string engine { get; set; }

	public string exe { get; set; }

	public string[] args { get; set; }

	public string[] required { get; set; }

	public bool shared { get; set; }

	public string[] process { get; set; }

	public string note { get; set; }
}
