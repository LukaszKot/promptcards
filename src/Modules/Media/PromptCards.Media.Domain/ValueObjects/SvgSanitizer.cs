using System.Collections.Frozen;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

using PromptCards.SharedKernel.Results;

namespace PromptCards.Media.Domain.ValueObjects;

internal static partial class SvgSanitizer
{
    private const int MaxDepth = 256;

    private static readonly XNamespace Svg = "http://www.w3.org/2000/svg";

    private static readonly XNamespace XLink = "http://www.w3.org/1999/xlink";

    private static readonly FrozenSet<XName> Elements = new[]
    {
        "svg", "g", "defs", "symbol", "use", "switch", "a", "title", "desc", "style", "image",
        "path", "rect", "circle", "ellipse", "line", "polyline", "polygon", "text", "tspan", "textPath",
        "marker", "linearGradient", "radialGradient", "stop", "pattern", "clipPath", "mask", "view",
        "filter", "feBlend", "feColorMatrix", "feComponentTransfer", "feComposite", "feConvolveMatrix", "feDiffuseLighting",
        "feDisplacementMap", "feDistantLight", "feDropShadow", "feFlood", "feFuncA", "feFuncB", "feFuncG", "feFuncR",
        "feGaussianBlur", "feMerge", "feMergeNode", "feMorphology", "feOffset", "fePointLight", "feSpecularLighting",
        "feSpotLight", "feTile", "feTurbulence",
    }.Select(name => Svg + name).ToFrozenSet();

    private static readonly FrozenSet<XName> Attributes = new XName[]
    {
        "id", "class", "style", "lang", "role", "aria-label", "aria-labelledby", "aria-describedby", "aria-hidden", "type", "media",
        "version", "viewBox", "preserveAspectRatio", "x", "y", "width", "height", "transform", "transform-origin",
        "requiredExtensions", "requiredFeatures", "systemLanguage",
        "d", "pathLength", "points", "cx", "cy", "r", "rx", "ry", "x1", "y1", "x2", "y2", "dx", "dy", "rotate",
        "textLength", "lengthAdjust", "startOffset", "method", "spacing", "side",
        "fx", "fy", "fr", "gradientUnits", "gradientTransform", "spreadMethod", "offset", "stop-color", "stop-opacity",
        "patternUnits", "patternContentUnits", "patternTransform", "clipPathUnits", "maskUnits", "maskContentUnits",
        "markerWidth", "markerHeight", "markerUnits", "refX", "refY", "orient", "marker-start", "marker-mid", "marker-end",
        "fill", "fill-opacity", "fill-rule", "stroke", "stroke-width", "stroke-opacity", "stroke-linecap", "stroke-linejoin",
        "stroke-miterlimit", "stroke-dasharray", "stroke-dashoffset", "color", "opacity", "display", "visibility", "overflow",
        "clip", "clip-path", "clip-rule", "mask", "mask-type", "filter", "paint-order", "vector-effect", "mix-blend-mode",
        "color-interpolation", "color-interpolation-filters", "color-rendering", "shape-rendering", "text-rendering", "image-rendering",
        "font", "font-family", "font-size", "font-size-adjust", "font-stretch", "font-style", "font-variant", "font-weight",
        "letter-spacing", "word-spacing", "text-anchor", "text-decoration", "dominant-baseline", "alignment-baseline", "baseline-shift",
        "direction", "unicode-bidi", "writing-mode", "pointer-events", "cursor",
        "filterUnits", "primitiveUnits", "in", "in2", "result", "mode", "values", "operator", "k1", "k2", "k3", "k4",
        "stdDeviation", "edgeMode", "order", "kernelMatrix", "divisor", "bias", "targetX", "targetY", "kernelUnitLength", "preserveAlpha",
        "surfaceScale", "diffuseConstant", "specularConstant", "specularExponent", "lighting-color", "flood-color", "flood-opacity",
        "scale", "xChannelSelector", "yChannelSelector", "azimuth", "elevation", "z", "pointsAtX", "pointsAtY", "pointsAtZ",
        "limitingConeAngle", "radius", "baseFrequency", "numOctaves", "seed", "stitchTiles", "tableValues", "slope", "intercept",
        "amplitude", "exponent",
        XNamespace.Xml + "space", XNamespace.Xml + "lang",
    }.ToFrozenSet();

    private static readonly XmlReaderSettings ReaderSettings = new() { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };

    private static readonly XmlWriterSettings WriterSettings = new()
    {
        Encoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
        NewLineHandling = NewLineHandling.Entitize,
        OmitXmlDeclaration = true,
    };

    public static Result<ReadOnlyMemory<byte>> Sanitize(ReadOnlyMemory<byte> bytes)
    {
        if (!HasSvgRoot(bytes))
        {
            return ImageContent.UnsupportedError;
        }

        XDocument document;
        try
        {
            if (IsTooDeep(bytes))
            {
                return ImageContent.InvalidSvgError;
            }

            using var reader = OpenReader(bytes);
            document = XDocument.Load(reader, LoadOptions.PreserveWhitespace);
        }
        catch (XmlException)
        {
            return ImageContent.InvalidSvgError;
        }

        if (document.Root!.Name != Svg + "svg")
        {
            return ImageContent.InvalidSvgError;
        }

        return Write(new XElement(
            Svg + "svg",
            new XAttribute("xmlns", Svg.NamespaceName),
            new XAttribute(XNamespace.Xmlns + "xlink", XLink.NamespaceName),
            AllowedContent(document.Root)));
    }

    private static IEnumerable<XObject> AllowedContent(XElement element) =>
        element.Attributes().Where(IsAllowed).Concat<XObject>(element.Nodes().Select(AllowedNode).OfType<XNode>());

    private static XNode? AllowedNode(XNode node) => node switch
    {
        XElement element when IsAllowed(element) => new XElement(element.Name, AllowedContent(element)),
        XText text => text,
        _ => null,
    };

    private static bool HasSvgRoot(ReadOnlyMemory<byte> bytes)
    {
        try
        {
            using var reader = OpenReader(bytes);

            return reader.MoveToContent() == XmlNodeType.Element && reader.LocalName == "svg";
        }
        catch (XmlException)
        {
            return false;
        }
    }

    private static bool IsTooDeep(ReadOnlyMemory<byte> bytes)
    {
        using var reader = OpenReader(bytes);
        while (reader.Read())
        {
            if (reader.Depth > MaxDepth)
            {
                return true;
            }
        }

        return false;
    }

    private static XmlReader OpenReader(ReadOnlyMemory<byte> bytes) => XmlReader.Create(new MemoryStream(bytes.ToArray()), ReaderSettings);

    private static ReadOnlyMemory<byte> Write(XElement root)
    {
        var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, WriterSettings))
        {
            root.Save(writer);
        }

        return stream.ToArray();
    }

    private static bool IsAllowed(XElement element) =>
        Elements.Contains(element.Name) && (element.Name.LocalName != "style" || (!element.HasElements && !UnsafeCss().IsMatch(element.Value)));

    private static bool IsAllowed(XAttribute attribute) =>
        attribute.Name == "href" || attribute.Name == XLink + "href"
            ? IsAllowedReference(attribute)
            : Attributes.Contains(attribute.Name) && !UnsafeCss().IsMatch(attribute.Value);

    private static bool IsAllowedReference(XAttribute attribute) =>
        attribute.Value.StartsWith('#')
        || (attribute.Parent!.Name == Svg + "image" && EmbeddedImage().IsMatch(attribute.Value));

    [GeneratedRegex(@"@import|\\|image(-set)?\s*\(|\bsrc\s*\(|url\((?>[ \t\r\n\f]*)(?![""']?#)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UnsafeCss();

    [GeneratedRegex(@"\Adata:image/(png|jpe?g|gif|webp);base64,", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex EmbeddedImage();
}
