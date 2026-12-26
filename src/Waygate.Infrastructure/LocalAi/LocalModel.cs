namespace Waygate.Infrastructure.LocalAi;

public sealed record LocalModel(string Id, string Name, LocalUse Use, IReadOnlyList<LocalFile> Files)
{
    private const string Host = "https://huggingface.co/";

    public static LocalModel SmallTexts { get; } = Gemma("gemma-4-e2b", "Gemma 4 E2B", "google/gemma-4-E2B-it-qat-q4_0-gguf/resolve/675cff42a74c774d6cb76f76d8eacb49b48c9b93/gemma-4-E2B_q4_0-it.gguf", "fa401b55b07ee70a54c6dae3903c783a6e65064312529ea57175cb5f8dec6634", 3349516256);

    public static LocalModel MediumTexts { get; } = Gemma("gemma-4-e4b", "Gemma 4 E4B", "google/gemma-4-E4B-it-qat-q4_0-gguf/resolve/4b4a2c1d584be7264f87aac328a1bc739ce81b6c/gemma-4-E4B_q4_0-it.gguf", "676c35070db6dbe52f93e9c864ee0fba4eddea94b9c875d9cb10daff453fbaee", 5154941280);

    public static LocalModel LargeTexts { get; } = Gemma("gemma-4-12b", "Gemma 4 12B", "google/gemma-4-12B-it-qat-q4_0-gguf/resolve/29d097773436b69ff9feafd636ab4cf873786537/gemma-4-12b-it-qat-q4_0.gguf", "93567e57a8fe10b23569b9d9ec38cd005deedf71e29477c421a4b83f418a538b", 6975879296);

    public static LocalModel Pictures { get; } = new(
        "flux-2-klein-4b",
        "FLUX.2 klein 4B",
        LocalUse.Pictures,
        [
            File("leejet/FLUX.2-klein-4B-GGUF/resolve/3b1f5a9dc3abb32238b053aeb3d823c30afdacbd/flux-2-klein-4b-Q4_0.gguf", "d1023499ef3f2f82ff7c50e6778495195c1b6cc34835741778868428111f9ff4", 2460378560, "--diffusion-model"),
            File("unsloth/Qwen3-4B-GGUF/resolve/22c9fc8a8c7700b76a1789366280a6a5a1ad1120/Qwen3-4B-Q4_K_M.gguf", "f6f851777709861056efcdad3af01da38b31223a3ba26e61a4f8bf3a2195813a", 2497281312, "--llm"),
            File("Comfy-Org/flux2-klein-4B/resolve/5b3abca5c0dc1ecd4eaf3340868d09063fc1c965/split_files/vae/flux2-vae.safetensors", "868fe7b343cc8f3a19dbcfcafbc3d5f888802be3f89bd81b65b3621a066ce8f3", 336211292, "--vae"),
        ]);

    public static IReadOnlyList<LocalModel> ForTexts { get; } = [SmallTexts, MediumTexts, LargeTexts];

    public static IReadOnlyList<LocalModel> All { get; } = [.. ForTexts, Pictures];

    public long Size => this.Files.Sum(f => f.Size);

    public static LocalModel Suggest(long memory) => memory < 12_000_000_000 ? SmallTexts : MediumTexts;

    private static LocalModel Gemma(string id, string name, string path, string sha256, long size) => new(id, name, LocalUse.Texts, [File(path, sha256, size, "--model")]);

    private static LocalFile File(string path, string sha256, long size, string option) => new(new Uri(Host + path, UriKind.Absolute), sha256, size, option);
}
