using System;
using System.Xml;
using Eplicta.Mets.Entities;
using FluentAssertions;
using Xunit;

namespace Eplicta.Mets.Tests;

public class OriginInfoDateTests
{
    private const string ModsNs = "http://www.loc.gov/mods/v3";
    private static readonly DateTime Captured = new(2026, 8, 28, 13, 21, 5, DateTimeKind.Utc);
    private static readonly DateTime Issued = new(2026, 3, 14, 9, 30, 0, DateTimeKind.Utc);

    private static XmlDocument Render(MetsData.ModsSectionData mods)
    {
        var metsData = new Builder()
            .SetModsSection(mods)
            .AddAltRecord(new MetsData.AltRecord())
            .AddAltRecord(new MetsData.AltRecord())
            .AddAltRecord(new MetsData.AltRecord())
            .AddMetsAttributes([new MetsData.MetsAttribute { Name = MetsData.EMetsAttributeName.ObjId, Value = string.Empty }])
            .AddFile(new DataFileSource { Data = [] })
            .Build();
        return new Renderer(metsData).Render(DateTime.MinValue);
    }

    private static MetsData.ModsSectionData Mods(DateTime? dateIssued, DateTime? dateCaptured, string publisher = null, string place = null)
    {
        return new MetsData.ModsSectionData
        {
            Identifier = "test-identifier",
            Url = new Uri("http://example.com/doc"),
            ModsTitle = "Test document",
            DateIssued = dateIssued,
            DateCaptured = dateCaptured,
            Publisher = publisher,
            Place = place == null ? null : new MetsData.PlaceInfo { PlaceTerm = place }
        };
    }

    private static XmlNode Select(XmlDocument document, string xpath)
    {
        var namespaces = new XmlNamespaceManager(document.NameTable);
        namespaces.AddNamespace("mods", ModsNs);
        return document.SelectSingleNode(xpath, namespaces);
    }

    private static string Text(XmlDocument document, string xpath)
    {
        var node = Select(document, xpath);
        node.Should().NotBeNull($"the rendered METS should contain {xpath}");
        return node.InnerText;
    }

    [Fact]
    public void Deserialize_WhenOnlyTheCaptureDateIsWritten_ShouldReadItBackWithoutADateIssued()
    {
        var document = Render(Mods(null, Captured));

        var originInfo = new Serializer().Deserialize(document).DmdSec.MdWrap.XmlData.Mods.OriginInfo;

        originInfo.Should().NotBeNull("originInfo carries the capture date");
        originInfo.DateIssued.Should().BeNull("no publish date was written");
        originInfo.DateCaptured.Should().NotBeNull("the capture date was written");
        originInfo.DateCaptured.Value.ToUniversalTime().Should().Be(Captured, "the capture date is read back as the instant that was written");
        originInfo.DateCaptured.Encoding.Should().Be("w3cdtf");
    }

    [Fact]
    public void Render_WhenBothDatesAreKnown_ShouldWriteBoth()
    {
        var document = Render(Mods(Issued, Captured));

        Text(document, "//mods:originInfo/mods:dateIssued").Should().Be("2026-03-14T09:30:00Z");
        Text(document, "//mods:originInfo/mods:dateCaptured").Should().Be("2026-08-28T13:21:05Z");
    }

    [Fact]
    public void Render_WhenNoDatePublisherOrPlaceIsKnown_ShouldLeaveOutOriginInfo()
    {
        var document = Render(Mods(null, null));

        Select(document, "//mods:originInfo").Should().BeNull("an empty originInfo says nothing and fails the MODS schemas");
    }

    [Fact]
    public void Render_WhenOnlyAPlaceIsKnown_ShouldKeepOriginInfo()
    {
        var document = Render(Mods(null, null, place: "Borås"));

        Text(document, "//mods:originInfo/mods:place/mods:placeTerm").Should().Be("Borås", "a place alone is still something to say");
    }

    [Fact]
    public void Render_WhenOnlyTheCaptureDateIsKnown_ShouldValidateAgainstFgsPubl()
    {
        var document = Render(Mods(null, Captured));

        var result = new MetsValidator().Validate(document, ModsVersion.ModsFgsPubl_1_0, MetsSchema.Default);

        result.Should().BeEmpty("FGS-PUBL 1.0 lets originInfo carry dateCaptured alone");
    }

    [Fact]
    public void Render_WhenOnlyTheCaptureDateIsKnown_ShouldWriteItAsDateCapturedAndNoDateIssued()
    {
        var document = Render(Mods(null, Captured));

        Select(document, "//mods:dateIssued").Should().BeNull("a collect date is not a publish date");
        Text(document, "//mods:originInfo/mods:dateCaptured").Should().Be("2026-08-28T13:21:05Z");
        Text(document, "//mods:originInfo/mods:dateCaptured/@encoding").Should().Be("w3cdtf");
    }

    [Fact]
    public void Render_WhenTheCaptureDateIsInLocalTime_ShouldWriteTheUtcInstant()
    {
        var document = Render(Mods(null, Captured.ToLocalTime()));

        Text(document, "//mods:originInfo/mods:dateCaptured").Should().Be("2026-08-28T13:21:05Z", "a local time is written as the UTC instant, like dateIssued");
    }

    [Fact]
    public void Render_WhenThePublishDateIsKnown_ShouldWriteOriginInfoAsBefore()
    {
        var document = Render(Mods(Issued, null, "Publisher", "Borås"));

        var originInfo = Select(document, "//mods:originInfo");

        originInfo.Should().NotBeNull("the publish date is written in originInfo");
        originInfo.OuterXml.Should().Be(
            "<mods:originInfo xmlns:mods=\"http://www.loc.gov/mods/v3\">" +
            "<mods:dateIssued encoding=\"w3cdtf\">2026-03-14T09:30:00Z</mods:dateIssued>" +
            "<mods:publisher>Publisher</mods:publisher>" +
            "<mods:place><mods:placeTerm>Borås</mods:placeTerm></mods:place>" +
            "</mods:originInfo>", "every package that has a publish date is sent exactly as before");
    }
}
