using System.Buffers.Binary;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.Modules.Media.Services;
using LittleExplorers.SharedKernel;

namespace LittleExplorers.Content.Tests;

/// <summary>Question illustrations, slice I2 (ADR-0012): upload rules, placeholder gate, release image field, signature, premium denial.</summary>
public sealed class ImageTests
{
    private const string Base = "/api/v1";
    private sealed record IdDto(Guid Id);
    private sealed record AssetDto(Guid Id, string Hash, int Width, int Height, string Format, string SourceType);

    private static Dictionary<string, string> Allow() => new() { ["Content:Images:AllowPlaceholders"] = "true" };

    private static string B64(byte[] data) => Convert.ToBase64String(data);

    private static string Sha256Hex(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static async Task<AssetDto> PlaceholderAsync(HttpClient client, string seed)
    {
        var response = await client.PostAsJsonAsync($"{Base}/cms/media/placeholder", new { seed });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AssetDto>())!;
    }

    private static async Task<Guid> CategoryAsync(HttpClient admin, string slug = "space")
    {
        var r = await admin.PostAsJsonAsync($"{Base}/cms/categories", new { slug, sortOrder = 1 });
        r.EnsureSuccessStatusCode();
        return (await r.Content.ReadFromJsonAsync<IdDto>())!.Id;
    }

    private static async Task SaveApprovedAsync(HttpClient admin, Guid id, string title, string? alt)
    {
        var body = new
        {
            title, shortAnswer = $"Кратко {title}", level5To7 = "Ниво1", level8To10 = "Ниво2", level11To12 = "Ниво3",
            learningObjective = "Цел", method = "original", engine = (string?)null, imageAlt = alt,
            quiz = new[] { new { kind = "true_false", prompt = "Прашање", options = new[] { "Точно", "Неточно" }, correctIndex = 0 } },
        };
        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{id}/translations/mk", body)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/mk/check", null)).EnsureSuccessStatusCode();
        (await admin.PostAsync($"{Base}/cms/questions/{id}/translations/mk/approve", null)).EnsureSuccessStatusCode();
    }

    private static async Task<Guid> QuestionAsync(HttpClient admin, Guid categoryId, bool isFree, string title, string? alt = "Слика", Guid? hero = null)
    {
        var q = await admin.PostAsJsonAsync($"{Base}/cms/questions", new { categoryId, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree });
        q.EnsureSuccessStatusCode();
        var id = (await q.Content.ReadFromJsonAsync<IdDto>())!.Id;
        (await admin.PostAsJsonAsync($"{Base}/cms/questions/{id}/sources", new { citation = "Извор", url = "https://example.org/x", dateChecked = "2026-12-01" })).EnsureSuccessStatusCode();
        if (hero is not null) (await admin.PutAsJsonAsync($"{Base}/cms/questions/{id}/hero-media", new { mediaId = hero })).EnsureSuccessStatusCode();
        await SaveApprovedAsync(admin, id, title, alt);
        return id;
    }

    private static JsonElement ItemOf(string json, string array, Guid id)
    {
        using var doc = JsonDocument.Parse(json);
        return doc.RootElement.GetProperty(array).EnumerateArray().Single(q => q.GetProperty("id").GetGuid() == id).Clone();
    }

    private static async Task<string> CatalogAsync(ContentApiFactory f, string path = "latest")
    {
        var response = await f.CreateClient().GetAsync($"{Base}/content/releases/mk/{path}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync();
    }

    // ---- upload rules

    [Fact]
    public async Task Upload_needs_a_staff_role_and_accepts_a_clean_png()
    {
        using var f = new ContentApiFactory();
        var png = PlaceholderImage.CreatePng("upload", 64, 48);
        var request = new { contentBase64 = B64(png), sourceType = "placeholder" };

        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().PostAsJsonAsync($"{Base}/cms/media", request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.ParentAsync()).PostAsJsonAsync($"{Base}/cms/media", request)).StatusCode);

        var admin = await f.AdminAsync();
        var created = await admin.PostAsJsonAsync($"{Base}/cms/media", request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var asset = (await created.Content.ReadFromJsonAsync<AssetDto>())!;
        Assert.Equal(("png", 64, 48, "placeholder"), (asset.Format, asset.Width, asset.Height, asset.SourceType));
        Assert.Equal(Sha256Hex(png), asset.Hash);

        // the same bytes are stored once
        var again = await admin.PostAsJsonAsync($"{Base}/cms/media", request);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains(asset.Id.ToString(), await again.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Upload_rejects_other_formats_bad_input_and_missing_rights()
    {
        using var f = new ContentApiFactory();
        var admin = await f.AdminAsync();
        var png = PlaceholderImage.CreatePng("rights", 32, 32);

        async Task<HttpStatusCode> Post(object body) => (await admin.PostAsJsonAsync($"{Base}/cms/media", body)).StatusCode;

        var gif = Encoding.ASCII.GetBytes("GIF89a\x01\0\x01\0\0\0\0;");
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = B64(gif), sourceType = "placeholder" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = B64(Encoding.UTF8.GetBytes("<svg/>")), sourceType = "placeholder" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = "###not base64###", sourceType = "placeholder" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = B64(png[..40]), sourceType = "placeholder" })); // truncated
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = B64(png), sourceType = "stock" }));
        // commissioned or licensed art needs the rights register entry
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = B64(png), sourceType = "commissioned" }));
        Assert.Equal(HttpStatusCode.BadRequest, await Post(new { contentBase64 = B64(png), sourceType = "licensed", author = "A", licence = "L", territory = "world" }));
        Assert.Equal(HttpStatusCode.Created, await Post(new
        {
            contentBase64 = B64(png), sourceType = "licensed", author = "A", licence = "Commercial app use", territory = "world",
            agreementRef = "AG-1", expiresOn = "2030-01-01",
        }));
    }

    [Fact]
    public async Task Upload_enforces_the_size_limit()
    {
        using var f = new ContentApiFactory(new() { ["Media:MaxBytes"] = "200" });
        var admin = await f.AdminAsync();
        var png = PlaceholderImage.CreatePng("big", 64, 64); // several KB
        Assert.True(png.Length > 200);
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge,
            (await admin.PostAsJsonAsync($"{Base}/cms/media", new { contentBase64 = B64(png), sourceType = "placeholder" })).StatusCode);
    }

    // ---- metadata removal (no web host needed)

    private static byte[] PngChunk(string type, byte[] data)
    {
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteUInt32BigEndian(chunk.AsSpan(0, 4), (uint)data.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 4);
        data.CopyTo(chunk, 8); // the checksum stays zero: the sanitizer does not verify it
        return chunk;
    }

    [Fact]
    public void Png_text_and_exif_chunks_and_trailing_data_are_removed()
    {
        var png = PlaceholderImage.CreatePng("meta", 40, 30);
        var iend = png.Length - 12;
        var dirty = png[..iend].Concat(PngChunk("tEXt", Encoding.ASCII.GetBytes("Author\0Jane Doe")))
            .Concat(PngChunk("eXIf", Encoding.ASCII.GetBytes("GPS-SECRET"))).Concat(png[iend..]).Concat(Encoding.ASCII.GetBytes("TRAILING-SECRET")).ToArray();

        var (image, error) = ImageSanitizer.Clean(dirty);
        Assert.Null(error);
        Assert.Equal(("png", 40, 30), (image!.Format, image.Width, image.Height));
        Assert.Equal(png, image.Bytes); // exactly the metadata-free original
        Assert.DoesNotContain("SECRET", Encoding.Latin1.GetString(image.Bytes), StringComparison.Ordinal);
    }

    [Fact]
    public void Jpeg_exif_and_comments_are_removed_and_the_picture_data_is_kept()
    {
        static byte[] Segment(byte marker, byte[] body)
        {
            var s = new byte[4 + body.Length];
            s[0] = 0xFF; s[1] = marker;
            BinaryPrimitives.WriteUInt16BigEndian(s.AsSpan(2, 2), (ushort)(body.Length + 2));
            body.CopyTo(s, 4);
            return s;
        }
        var scan = new byte[] { 0x12, 0x34, 0xFF, 0x00, 0x56 };
        var jpeg = new byte[] { 0xFF, 0xD8 }
            .Concat(Segment(0xE0, Encoding.ASCII.GetBytes("JFIF\0\x01\x01\0\0\x01\0\x01\0\0")))
            .Concat(Segment(0xE1, Encoding.ASCII.GetBytes("Exif\0\0GPS-SECRET")))
            .Concat(Segment(0xFE, Encoding.ASCII.GetBytes("COMMENT-SECRET")))
            .Concat(Segment(0xC0, [8, 0, 20, 0, 30, 1, 1, 0x11, 0]))
            .Concat(Segment(0xDA, [1, 1, 0, 0, 63, 0]))
            .Concat(scan).Concat(new byte[] { 0xFF, 0xD9 }).ToArray();

        var (image, error) = ImageSanitizer.Clean(jpeg);
        Assert.Null(error);
        Assert.Equal(("jpeg", 30, 20), (image!.Format, image.Width, image.Height));
        var text = Encoding.Latin1.GetString(image.Bytes);
        Assert.DoesNotContain("SECRET", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Exif", text, StringComparison.Ordinal);
        Assert.Contains("JFIF", text, StringComparison.Ordinal);
        Assert.Contains(Encoding.Latin1.GetString(scan), text, StringComparison.Ordinal);
        Assert.Equal(0xD9, image.Bytes[^1]);
    }

    [Fact]
    public void Jpeg_jfif_segment_with_an_unexpected_length_is_dropped_and_a_truncated_one_is_rejected()
    {
        static byte[] Segment(byte marker, byte[] body)
        {
            var s = new byte[4 + body.Length];
            s[0] = 0xFF; s[1] = marker;
            BinaryPrimitives.WriteUInt16BigEndian(s.AsSpan(2, 2), (ushort)(body.Length + 2));
            body.CopyTo(s, 4);
            return s;
        }
        var oversizedJfif = Encoding.ASCII.GetBytes("JFIF\0").Concat(Encoding.ASCII.GetBytes("TRAILING-SECRET-PAYLOAD")).ToArray();
        var tail = Segment(0xC0, [8, 0, 20, 0, 30, 1, 1, 0x11, 0]).Concat(Segment(0xDA, [1, 1, 0, 0, 63, 0]))
            .Concat(new byte[] { 0x12, 0xFF, 0xD9 }).ToArray();

        var odd = new byte[] { 0xFF, 0xD8 }.Concat(Segment(0xE0, oversizedJfif)).Concat(tail).ToArray();
        var (image, error) = ImageSanitizer.Clean(odd);
        Assert.Null(error);
        Assert.DoesNotContain("SECRET", Encoding.Latin1.GetString(image!.Bytes), StringComparison.Ordinal);

        var truncated = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x40 }.Concat(Encoding.ASCII.GetBytes("JFIF\0\x01")).ToArray();
        var (none, truncatedError) = ImageSanitizer.Clean(truncated);
        Assert.Null(none);
        Assert.NotNull(truncatedError);
    }

    private static byte[] WebpChunk(string type, byte[] payload)
    {
        var chunk = new byte[8 + payload.Length + (payload.Length & 1)];
        Encoding.ASCII.GetBytes(type).CopyTo(chunk, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(chunk.AsSpan(4, 4), (uint)payload.Length);
        payload.CopyTo(chunk, 8);
        return chunk;
    }

    private static byte[] Webp(params byte[][] chunks)
    {
        var body = Encoding.ASCII.GetBytes("WEBP").Concat(chunks.SelectMany(c => c)).ToArray();
        var file = new byte[8 + body.Length];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(file, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4, 4), (uint)body.Length);
        body.CopyTo(file, 8);
        return file;
    }

    [Fact]
    public void Webp_exif_and_xmp_are_removed_and_animation_is_refused()
    {
        var lossless = new byte[6];
        lossless[0] = 0x2F;
        BinaryPrimitives.WriteUInt32LittleEndian(lossless.AsSpan(1, 4), 9u | (19u << 14)); // 10 x 20
        var vp8x = new byte[10];
        vp8x[0] = 0x08 | 0x04; // EXIF and XMP flags
        vp8x[4] = 9; vp8x[7] = 19;
        var dirty = Webp(WebpChunk("VP8X", vp8x), WebpChunk("VP8L", lossless),
            WebpChunk("EXIF", Encoding.ASCII.GetBytes("GPS-SECRET")), WebpChunk("XMP ", Encoding.ASCII.GetBytes("XMP-SECRET")));

        var (image, error) = ImageSanitizer.Clean(dirty);
        Assert.Null(error);
        Assert.Equal(("webp", 10, 20), (image!.Format, image.Width, image.Height));
        Assert.DoesNotContain("SECRET", Encoding.Latin1.GetString(image.Bytes), StringComparison.Ordinal);
        Assert.Equal((uint)(image.Bytes.Length - 8), BinaryPrimitives.ReadUInt32LittleEndian(image.Bytes.AsSpan(4, 4)));
        var flags = image.Bytes[12 + 8]; // first chunk is VP8X, its first payload byte
        Assert.Equal(0, flags & (0x08 | 0x04 | 0x20));

        var animated = new byte[10];
        animated[0] = 0x02;
        Assert.NotNull(ImageSanitizer.Clean(Webp(WebpChunk("VP8X", animated), WebpChunk("VP8L", lossless))).Error);
    }

    // ---- placeholder generator

    [Fact]
    public void Placeholder_art_is_deterministic_valid_and_has_no_third_party_input()
    {
        var a = PlaceholderImage.CreatePng("moon");
        Assert.Equal(a, PlaceholderImage.CreatePng("moon"));
        Assert.NotEqual(a, PlaceholderImage.CreatePng("sun"));
        var (image, error) = ImageSanitizer.Clean(a);
        Assert.Null(error);
        Assert.Equal(("png", 480, 360), (image!.Format, image.Width, image.Height));
        Assert.Equal(a, image.Bytes);
        Assert.Throws<ArgumentOutOfRangeException>(() => PlaceholderImage.CreatePng("x", 4, 4));
    }

    // ---- publish gate

    [Fact]
    public async Task A_release_with_placeholder_art_is_blocked_by_default()
    {
        using var f = new ContentApiFactory(new() { ["Content:Images:AllowPlaceholders"] = "false" });
        var admin = await f.AdminAsync();
        var asset = await PlaceholderAsync(admin, "blocked");
        await QuestionAsync(admin, await CategoryAsync(admin), true, "Блокирано", hero: asset.Id);

        var response = await admin.PostAsync($"{Base}/cms/releases/mk", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("placeholder", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Empty((await admin.GetFromJsonAsync<JsonElement[]>($"{Base}/cms/releases"))!);
    }

    [Fact]
    public async Task A_release_with_placeholder_art_publishes_when_the_switch_allows_it()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var asset = await PlaceholderAsync(admin, "allowed");
        await QuestionAsync(admin, await CategoryAsync(admin), true, "Дозволено", hero: asset.Id);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Base}/cms/releases/mk", null)).StatusCode);
    }

    [Fact]
    public async Task An_image_needs_alt_text_in_the_language_and_the_require_switch_is_off_by_default()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var asset = await PlaceholderAsync(admin, "alt");
        var category = await CategoryAsync(admin);
        await QuestionAsync(admin, category, true, "Без алт", alt: null, hero: asset.Id);
        var response = await admin.PostAsync($"{Base}/cms/releases/mk", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("alt text", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        // questions without any image publish fine while the "image required" switch is off
        using var g = new ContentApiFactory();
        var admin2 = await g.AdminAsync();
        await QuestionAsync(admin2, await CategoryAsync(admin2), true, "Без слика");
        Assert.Equal(HttpStatusCode.OK, (await admin2.PostAsync($"{Base}/cms/releases/mk", null)).StatusCode);
    }

    [Fact]
    public async Task The_image_required_switch_blocks_a_release_with_an_imageless_question()
    {
        using var f = new ContentApiFactory(new() { ["Content:Images:RequireImage"] = "true", ["Content:Images:AllowPlaceholders"] = "true" });
        var admin = await f.AdminAsync();
        await QuestionAsync(admin, await CategoryAsync(admin), true, "Без слика");
        var response = await admin.PostAsync($"{Base}/cms/releases/mk", null);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("images are required", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    // ---- release content

    [Fact]
    public async Task The_release_carries_image_id_hash_size_and_alt_and_never_the_bytes()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var hero = await PlaceholderAsync(admin, "hero");
        var cover = await PlaceholderAsync(admin, "cover");
        var category = await CategoryAsync(admin);
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/translations/mk", new { name = "Вселена", imageAlt = "Корица" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/cover-media", new { mediaId = cover.Id })).EnsureSuccessStatusCode();
        var question = await QuestionAsync(admin, category, true, "Со слика", alt: "Месечина над планина", hero: hero.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();

        var body = await CatalogAsync(f);
        var image = ItemOf(body, "questions", question).GetProperty("image");
        Assert.Equal(new[] { "alt", "h", "hash", "id", "w" }, image.EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
        Assert.Equal(hero.Id, image.GetProperty("id").GetGuid());
        Assert.Equal(hero.Hash, image.GetProperty("hash").GetString());
        Assert.Equal((480, 360), (image.GetProperty("w").GetInt32(), image.GetProperty("h").GetInt32()));
        Assert.Equal("Месечина над планина", image.GetProperty("alt").GetString());

        var coverJson = ItemOf(body, "categories", category).GetProperty("image");
        Assert.Equal(cover.Hash, coverJson.GetProperty("hash").GetString());
        Assert.Equal("Корица", coverJson.GetProperty("alt").GetString());
        Assert.DoesNotContain("iVBOR", body, StringComparison.Ordinal); // Base64 of a PNG header: the bytes are not in the JSON
        Assert.True(body.Length < 20000);
    }

    [Fact]
    public async Task Attaching_an_image_puts_the_translations_back_into_review_and_alt_text_is_reviewed_text()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var asset = await PlaceholderAsync(admin, "review");
        var question = await QuestionAsync(admin, await CategoryAsync(admin), true, "Преглед", alt: "Прва алт");

        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{question}/hero-media", new { mediaId = asset.Id })).EnsureSuccessStatusCode();
        var view = await admin.GetFromJsonAsync<JsonElement>($"{Base}/cms/questions/{question}");
        Assert.Equal(asset.Id, view.GetProperty("heroMediaId").GetGuid());
        var translation = view.GetProperty("translations")[0];
        Assert.Equal("machine_draft", translation.GetProperty("status").GetString());
        Assert.Equal("Прва алт", translation.GetProperty("imageAlt").GetString());

        // unknown images cannot be attached
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"{Base}/cms/questions/{question}/hero-media", new { mediaId = Guid.NewGuid() })).StatusCode);
    }

    [Fact]
    public async Task A_release_published_before_images_stays_valid_and_unchanged()
    {
        var pem = NewKeyPem();
        var settings = Allow();
        settings["Content:Signing:PrivateKeyPem"] = pem;
        using var f = new ContentApiFactory(settings);
        var admin = await f.AdminAsync();
        var question = await QuestionAsync(admin, await CategoryAsync(admin), true, "Старо");
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();

        var v1 = await f.CreateClient().GetAsync($"{Base}/content/releases/mk/1");
        var v1Bytes = await v1.Content.ReadAsByteArrayAsync();
        var v1Text = Encoding.UTF8.GetString(v1Bytes);
        Assert.DoesNotContain("\"image\"", v1Text, StringComparison.Ordinal); // the field is optional and absent
        Assert.Equal("Старо", ItemOf(v1Text, "questions", question).GetProperty("title").GetString());
        Assert.True(ReleaseSignature.Verify(PublicPemOf(pem), v1Bytes, v1.Headers.GetValues("X-Release-Signature").Single()));
        // publishing again without any change is still refused (images did not make the payload differ)
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Base}/cms/releases/mk", null)).StatusCode);

        // an image added later makes a new version; version 1 is untouched
        var asset = await PlaceholderAsync(admin, "later");
        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{question}/hero-media", new { mediaId = asset.Id })).EnsureSuccessStatusCode();
        await SaveApprovedAsync(admin, question, "Старо", "Алт");
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        Assert.Contains("\"image\"", await CatalogAsync(f, "2"), StringComparison.Ordinal);
        Assert.Equal(v1Bytes, await f.CreateClient().GetByteArrayAsync($"{Base}/content/releases/mk/1"));
    }

    private static string NewKeyPem()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return key.ExportPkcs8PrivateKeyPem();
    }

    private static string PublicPemOf(string privatePem)
    {
        using var key = ECDsa.Create();
        key.ImportFromPem(privatePem);
        return key.ExportSubjectPublicKeyInfoPem();
    }

    [Fact]
    public async Task The_image_hash_is_inside_the_signed_payload()
    {
        var pem = NewKeyPem();
        var settings = Allow();
        settings["Content:Signing:PrivateKeyPem"] = pem;
        using var f = new ContentApiFactory(settings);
        var admin = await f.AdminAsync();
        var asset = await PlaceholderAsync(admin, "signed");
        await QuestionAsync(admin, await CategoryAsync(admin), true, "Потпишано", hero: asset.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();

        var response = await f.CreateClient().GetAsync($"{Base}/content/releases/mk/latest");
        var bytes = await response.Content.ReadAsByteArrayAsync();
        var signature = response.Headers.GetValues("X-Release-Signature").Single();
        var text = Encoding.UTF8.GetString(bytes);
        Assert.Contains(asset.Hash, text, StringComparison.Ordinal);
        Assert.True(ReleaseSignature.Verify(PublicPemOf(pem), bytes, signature));

        // swapping the image for another file (a different hash) breaks the signature
        var other = Sha256Hex(Encoding.ASCII.GetBytes("another image"));
        var tampered = Encoding.UTF8.GetBytes(text.Replace(asset.Hash, other, StringComparison.Ordinal));
        Assert.False(ReleaseSignature.Verify(PublicPemOf(pem), tampered, signature));
    }

    // ---- premium and fetch

    [Fact]
    public async Task Premium_images_are_neither_listed_nor_served_without_an_entitlement()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var freeArt = await PlaceholderAsync(admin, "free");
        var premiumArt = await PlaceholderAsync(admin, "premium");
        var coverArt = await PlaceholderAsync(admin, "cover");
        var unusedArt = await PlaceholderAsync(admin, "unused");
        var category = await CategoryAsync(admin);
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/translations/mk", new { name = "Вселена", imageAlt = "Корица" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/cover-media", new { mediaId = coverArt.Id })).EnsureSuccessStatusCode();
        var free = await QuestionAsync(admin, category, true, "Бесплатно", hero: freeArt.Id);
        var premium = await QuestionAsync(admin, category, false, "Премиум", hero: premiumArt.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();

        // the anonymous catalog: titles only for the premium question, so no image either; free question and category keep theirs
        var catalog = await CatalogAsync(f);
        Assert.False(ItemOf(catalog, "questions", premium).TryGetProperty("image", out _));
        Assert.DoesNotContain(premiumArt.Hash, catalog, StringComparison.Ordinal);
        Assert.Equal(freeArt.Hash, ItemOf(catalog, "questions", free).GetProperty("image").GetProperty("hash").GetString());
        Assert.Equal(coverArt.Hash, ItemOf(catalog, "categories", category).GetProperty("image").GetProperty("hash").GetString());

        var anon = f.CreateClient();
        var familyId = Guid.NewGuid();
        var entitled = await f.ParentAsync("entitled", familyId);
        await f.GrantAsync(familyId);
        var plain = await f.ParentAsync("plain");

        // public art: anonymous, immutable, exactly the registered bytes
        foreach (var art in new[] { freeArt, coverArt })
        {
            var ok = await anon.GetAsync($"{Base}/media/images/{art.Hash}");
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Equal("image/png", ok.Content.Headers.ContentType!.MediaType);
            Assert.True(ok.Headers.CacheControl!.Public);
            Assert.Equal(art.Hash, Sha256Hex(await ok.Content.ReadAsByteArrayAsync()));
            Assert.Empty(ok.Headers.Where(h => h.Key.Equals("Set-Cookie", StringComparison.OrdinalIgnoreCase)));
        }

        // premium art: 401 anonymous, 403 without entitlement, 200 with one (private cache)
        var url = $"{Base}/media/images/{premiumArt.Hash}";
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await plain.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync(url)).StatusCode); // staff are not entitled either
        var granted = await entitled.GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, granted.StatusCode);
        Assert.True(granted.Headers.CacheControl!.Private);
        Assert.Equal(premiumArt.Hash, Sha256Hex(await granted.Content.ReadAsByteArrayAsync()));

        // the entitled full release does carry the premium image reference
        var full = await (await entitled.GetAsync($"{Base}/content/releases/mk/latest/full")).Content.ReadAsStringAsync();
        Assert.Equal(premiumArt.Hash, ItemOf(full, "questions", premium).GetProperty("image").GetProperty("hash").GetString());

        // unattached, unknown and malformed hashes are not served
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/{unusedArt.Hash}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/{new string('a', 64)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/..%2F..%2Fsecret")).StatusCode);
    }

    [Fact]
    public async Task An_attached_image_is_not_served_until_a_release_publishes_it()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "draft");
        var cover = await PlaceholderAsync(admin, "draft-cover");
        var category = await CategoryAsync(admin);
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/translations/mk", new { name = "Вселена", imageAlt = "Корица" })).EnsureSuccessStatusCode();
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/cover-media", new { mediaId = cover.Id })).EnsureSuccessStatusCode();
        await QuestionAsync(admin, category, true, "Нацрт", hero: art.Id);
        var anon = f.CreateClient();

        // attached in the CMS but not released: neither the hero image nor the cover is public
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/{cover.Hash}")).StatusCode);

        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{cover.Hash}")).StatusCode);
    }

    [Fact]
    public async Task Visibility_follows_the_latest_release_when_a_free_question_becomes_premium()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "flip");
        var category = await CategoryAsync(admin);
        var question = await QuestionAsync(admin, category, true, "Преклопување", hero: art.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        // the draft changes, the published release does not: the catalog still names the image, so it stays fetchable
        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{question}", new { categoryId = category, tags = new[] { "sky" }, ageBands = new[] { "5-7" }, isFree = false })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        // the new release makes it premium-only
        await SaveApprovedAsync(admin, question, "Преклопување", "Слика");
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
    }

    [Fact]
    public async Task An_image_dropped_from_the_latest_release_stops_being_served()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "dropped");
        var category = await CategoryAsync(admin);
        var question = await QuestionAsync(admin, category, true, "Слика се губи", hero: art.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        (await admin.PutAsJsonAsync($"{Base}/cms/questions/{question}/hero-media", new { mediaId = (Guid?)null })).EnsureSuccessStatusCode();
        await SaveApprovedAsync(admin, question, "Слика се губи", null);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
    }

    [Fact]
    public async Task An_image_that_is_both_a_cover_and_premium_art_is_public_only_through_the_published_cover()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "both");
        var category = await CategoryAsync(admin);
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/translations/mk", new { name = "Вселена", imageAlt = "Корица" })).EnsureSuccessStatusCode();
        await QuestionAsync(admin, category, false, "Премиум со иста слика", hero: art.Id);
        var anon = f.CreateClient();

        // premium art attached, cover not yet set: premium-only once released
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        // the cover is set in the draft only: still premium-only until it is released
        (await admin.PutAsJsonAsync($"{Base}/cms/categories/{category}/cover-media", new { mediaId = art.Id })).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        // released as a cover, the anonymous catalog names it, so it is public (the public use wins)
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
    }

    // ---- slice I5: withdraw, cache lifetime, fetch rate limit

    [Fact]
    public async Task Withdrawing_an_asset_needs_staff_stops_serving_it_and_blocks_new_use()
    {
        using var f = new ContentApiFactory(Allow());
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "withdraw");
        var other = await PlaceholderAsync(admin, "withdraw-other");
        var category = await CategoryAsync(admin);
        var question = await QuestionAsync(admin, category, true, "Повлечено", hero: art.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        var anon = f.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.PostAsync($"{Base}/cms/media/{art.Id}/withdraw", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await (await f.ParentAsync()).PostAsync($"{Base}/cms/media/{art.Id}/withdraw", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"{Base}/cms/media/{Guid.NewGuid()}/withdraw", null)).StatusCode);

        var withdrawn = await admin.PostAsync($"{Base}/cms/media/{art.Id}/withdraw", null);
        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        Assert.Contains("withdrawn", await withdrawn.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"{Base}/cms/media/{art.Id}/withdraw", null)).StatusCode); // idempotent

        // no longer served, even though the last release used it
        Assert.Equal(HttpStatusCode.NotFound, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
        // cannot be attached again, and a new release that still carries it is refused
        var attach = await admin.PutAsJsonAsync($"{Base}/cms/questions/{question}/hero-media", new { mediaId = art.Id });
        Assert.Equal(HttpStatusCode.BadRequest, attach.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await admin.PostAsync($"{Base}/cms/releases/mk", null)).StatusCode);
        // other assets are unaffected
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{Base}/cms/media/{other.Id}")).StatusCode);
    }

    [Fact]
    public async Task The_cache_lifetime_of_a_public_image_is_configurable()
    {
        using var f = new ContentApiFactory(new() { ["Content:Images:AllowPlaceholders"] = "true", ["Media:PublicMaxAgeSeconds"] = "86400" });
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "ttl");
        await QuestionAsync(admin, await CategoryAsync(admin), true, "Кеш", hero: art.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();

        var response = await f.CreateClient().GetAsync($"{Base}/media/images/{art.Hash}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("public, max-age=86400, immutable", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Image_fetches_are_rate_limited_per_client_and_staff_calls_are_not()
    {
        using var f = new ContentApiFactory(new() { ["Content:Images:AllowPlaceholders"] = "true", ["Media:FetchRequestsPerMinute"] = "3" });
        var admin = await f.AdminAsync();
        var art = await PlaceholderAsync(admin, "limit");
        await QuestionAsync(admin, await CategoryAsync(admin), true, "Лимит", hero: art.Id);
        (await admin.PostAsync($"{Base}/cms/releases/mk", null)).EnsureSuccessStatusCode();
        var anon = f.CreateClient();

        for (var i = 0; i < 3; i++) Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await anon.GetAsync($"{Base}/media/images/{art.Hash}")).StatusCode);

        for (var i = 0; i < 5; i++) Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync($"{Base}/cms/media/{art.Id}")).StatusCode);
    }
}
