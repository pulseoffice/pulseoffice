"""Ledger categories whose features the generator libraries cannot express: the workbook is written by ledger.py and the
missing parts are added to the package XML as the ODF 1.3 and ECMA-376 specifications describe them."""
import math
import re
import struct

from common import png, zip_add, zip_replace

NAMESPACES = {
    "office": "urn:oasis:names:tc:opendocument:xmlns:office:1.0",
    "table": "urn:oasis:names:tc:opendocument:xmlns:table:1.0",
    "text": "urn:oasis:names:tc:opendocument:xmlns:text:1.0",
    "draw": "urn:oasis:names:tc:opendocument:xmlns:drawing:1.0",
    "svg": "urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0",
    "style": "urn:oasis:names:tc:opendocument:xmlns:style:1.0",
    "fo": "urn:oasis:names:tc:opendocument:xmlns:xsl-fo-compatible:1.0",
    "xlink": "http://www.w3.org/1999/xlink",
    "script": "urn:oasis:names:tc:opendocument:xmlns:script:1.0",
    "dc": "http://purl.org/dc/elements/1.1/",
}


class OdsContent:
    def __init__(self, xml):
        self.xml = xml
        root = re.search(r"<office:document-content\b[^>]*>", xml).group(0)
        missing = "".join(' xmlns:%s="%s"' % (prefix, uri) for prefix, uri in NAMESPACES.items() if "xmlns:%s=" % prefix not in root)
        self.xml = xml.replace(root, root[:-1] + missing + ">", 1)

    def styles(self, fragment):
        if "<office:automatic-styles/>" in self.xml:
            self.xml = self.xml.replace("<office:automatic-styles/>", "<office:automatic-styles>%s</office:automatic-styles>" % fragment, 1)
        else:
            self.xml = self.xml.replace("</office:automatic-styles>", fragment + "</office:automatic-styles>", 1)

    def spreadsheet_start(self, fragment):
        tag = re.search(r"<office:spreadsheet\b[^>]*>", self.xml).group(0)
        self.xml = self.xml.replace(tag, tag + fragment, 1)

    def spreadsheet_end(self, fragment):
        self.xml = self.xml.replace("</office:spreadsheet>", fragment + "</office:spreadsheet>", 1)

    def table_start(self, name, fragment):
        tag = re.search(r'<table:table\b[^>]*table:name="%s"[^>]*>' % re.escape(name), self.xml).group(0)
        self.xml = self.xml.replace(tag, tag + fragment, 1)

    def after_table(self, name, fragment):
        start = re.search(r'<table:table\b[^>]*table:name="%s"[^>]*>' % re.escape(name), self.xml).start()
        end = self.xml.index("</table:table>", start) + len("</table:table>")
        self.xml = self.xml[:end] + fragment + self.xml[end:]


def sheet_part(path, name):
    import zipfile
    with zipfile.ZipFile(path) as package:
        workbook = package.read("xl/workbook.xml").decode("utf-8")
        relations = package.read("xl/_rels/workbook.xml.rels").decode("utf-8")
    rid = re.search(r'<(?:\w+:)?sheet\b[^>]*name="%s"[^>]*r:id="(rId\d+)"' % re.escape(name), workbook).group(1)
    target = re.search(r'<Relationship\b[^>]*Id="%s"[^>]*Target="([^"]+)"' % rid, relations)
    if target is None:
        target = re.search(r'<Relationship\b[^>]*Target="([^"]+)"[^>]*Id="%s"' % rid, relations)
    return "xl/" + target.group(1).lstrip("/").removeprefix("xl/")


def after_sheet_data(xml, fragment):
    if "<sheetData/>" in xml:
        return xml.replace("<sheetData/>", "<sheetData/>" + fragment, 1)
    return xml.replace("</sheetData>", "</sheetData>" + fragment, 1)


def wave():
    rate, samples = 8000, 800
    data = bytes(128 + int(60 * math.sin(2 * math.pi * 440 * k / rate)) for k in range(samples))
    header = b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVEfmt " + struct.pack("<IHHIIHH", 16, 1, 1, rate, rate, 1, 8)
    return header + b"data" + struct.pack("<I", len(data)) + data


class DataTools:
    def __init__(self, book_type, formula_type):
        self.book_type = book_type
        self.formula_type = formula_type

    def build(self, rng, text, index):
        book = self.book_type()
        data = book.sheet("Data")
        for c, head in enumerate(["Item", "Price", "Units"]):
            data.set(0, c, head)
        rows = rng.randint(5, 9)
        for r in range(1, rows + 1):
            data.set(r, 0, text.words(1)[0] + str(r))
            data.set(r, 1, rng.randint(1, 90))
            data.set(r, 2, rng.randint(1, 20))
        criteria = book.sheet("Criteria")
        criteria.set(0, 0, "Price")
        limit = rng.randint(20, 60)
        criteria.set(1, 0, ">%d" % limit)
        quarters = []
        for name in ("Q1", "Q2"):
            q = book.sheet(name)
            q.set(0, 0, "Region")
            q.set(0, 1, "Sales")
            for r, region in enumerate(["North", "South", "East"], start=1):
                q.set(r, 0, region)
                q.set(r, 1, rng.randint(10, 400))
            quarters.append(q)
        summary = book.sheet("Summary")
        summary.set(0, 0, text.title())
        best = [rng.randint(100, 200), rng.randint(100, 200)]
        worst = [rng.randint(1, 50), rng.randint(1, 50)]
        comment = text.sentence()
        author = "Grace"
        before = rng.randint(1, 9)
        events = "Standard.Module1.OnActivate"
        book.patches = {"ods": lambda path: self.ods(path, rows, best, worst, comment, author, before, events),
                        "xlsx": lambda path: self.xlsx(path, rows, best, worst, comment)}
        for name in ("Best", "Worst"):
            book.probe("ledger.scenarios.name", "ledger_cells_Sheet", "Scenarios.[Name=%s].Name" % name, name, sheet="Data",
                       location="Data!B2:B3", what="scenario " + name)
        book.probe("ledger.scenarios.comment", "ledger_cells_Sheet", "Scenarios.[Name=Best].Comment", comment, sheet="Data",
                   location="Data!B2:B3", what="scenario comment")
        book.probe("ledger.scenarios.values", "ledger_cells_Sheet", "Scenarios.[Name=Best].Values", str(best[0]), sheet="Data",
                   compare="contains", location="Data!B2", what="scenario cell value")
        book.probe("ledger.consolidation.function", "ledger_book_Describe", "Consolidation.Function", "Average",
                   location="Summary", what="consolidation function")
        book.probe("ledger.consolidation.sources", "ledger_book_Describe", "Consolidation.Sources.#", 2, location="Q1, Q2",
                   what="consolidation source ranges")
        book.probe("ledger.consolidation.labels", "ledger_book_Describe", "Consolidation.TopRowLabels", True, location="Summary",
                   what="consolidation uses the top row as labels")
        book.probe("ledger.filter.advanced", "ledger_filter_State", "AdvancedFilter", "Criteria", sheet="Data", compare="icontains",
                   location="Data!A1:C%d" % (rows + 1), what="advanced filter with a criteria range")
        book.probe("ledger.labels.ranges", "ledger_cells_Sheet", "LabelRanges.#", 1, sheet="Data", location="Data!A1:C1",
                   what="column label range", formats=["ods"])
        book.probe("ledger.events.activate", "ledger_cells_Sheet", "Events", "OnActivate", sheet="Data", compare="icontains",
                   location="Data", what="macro bound to the sheet activation event", formats=["ods"])
        book.probe("ledger.changes.author", "ledger_book_Describe", "TrackedChanges", author, compare="contains",
                   location="Data!B2", what="tracked cell change with its author", formats=["ods"])
        book.probe("ledger.changes.recording", "ledger_book_Describe", "TrackedChanges.IsRecording", True,
                   what="change recording switched on", formats=["ods"])
        return book, ("Data tools: two scenarios on Data!B2:B3, consolidation of Q1 and Q2 into Summary (average, labels), "
                      "an advanced filter with a criteria range (both formats); label ranges, a sheet event binding and a "
                      "tracked cell change with recording on (ODS: XLSX has no label ranges or sheet event bindings, and "
                      "shared-workbook revisions are not read).")

    def ods(self, path, rows, best, worst, comment, author, before, events):
        def transform(xml):
            content = OdsContent(xml)
            content.spreadsheet_start(
                '<table:tracked-changes table:track-changes="true"><table:cell-content-change table:id="ct1">'
                '<table:cell-address table:column="1" table:row="1" table:table="0"/><office:change-info>'
                '<dc:creator>%s</dc:creator><dc:date>2025-03-01T10:00:00</dc:date></office:change-info><table:previous>'
                '<table:change-track-table-cell office:value-type="float" office:value="%d"><text:p>%d</text:p>'
                '</table:change-track-table-cell></table:previous></table:cell-content-change></table:tracked-changes>'
                '<table:label-ranges><table:label-range table:label-cell-range-address="$Data.$A$1:.$C$1" '
                'table:data-cell-range-address="$Data.$A$2:.$C$%d" table:orientation="column"/></table:label-ranges>'
                % (author, before, before, rows + 1))
            content.table_start("Data",
                '<office:event-listeners><script:event-listener script:language="ooo:script" script:event-name="dom:DOMFocusIn" '
                'xlink:href="vnd.sun.star.script:%s?language=Basic&amp;location=document" xlink:type="simple"/>'
                '</office:event-listeners>' % events)
            scenarios = "".join(
                '<table:table table:name="%s"><table:scenario table:display-border="true" table:border-color="#000080" '
                'table:is-active="false" table:protected="false" table:scenario-ranges="$Data.$B$2:.$B$3" table:comment="%s"/>'
                '<table:table-column/>%s</table:table>' % (
                    name, comment if name == "Best" else "", "".join(
                        '<table:table-row><table:table-cell office:value-type="float" office:value="%d"><text:p>%d</text:p>'
                        '</table:table-cell></table:table-row>' % (v, v) for v in values))
                for name, values in (("Best", best), ("Worst", worst)))
            content.after_table("Data", scenarios)
            ranges = ('<table:database-range table:name="__Anonymous_Sheet_DB__0" table:target-range-address="$Data.$A$1:.$C$%d">'
                      '<table:filter table:condition-source="cell-range" table:condition-source-range-address="$Criteria.$A$1:.$A$2"/>'
                      '</table:database-range>' % (rows + 1))
            if "</table:database-ranges>" in content.xml:
                content.xml = content.xml.replace("</table:database-ranges>", ranges + "</table:database-ranges>", 1)
            else:
                content.spreadsheet_end("<table:database-ranges>%s</table:database-ranges>" % ranges)
            content.spreadsheet_end(
                '<table:consolidation table:function="average" table:source-cell-range-addresses="$Q1.$A$1:.$B$4 $Q2.$A$1:.$B$4" '
                'table:target-cell-address="$Summary.$A$3" table:use-labels="both" table:link-to-source-data="false"/>')
            return content.xml
        zip_replace(path, "content.xml", transform)

    def xlsx(self, path, rows, best, worst, comment):
        data = sheet_part(path, "Data")
        summary = sheet_part(path, "Summary")
        scenarios = '<scenarios current="0" show="0">%s</scenarios>' % "".join(
            '<scenario name="%s" locked="0" count="2" user="Direct Tests" comment="%s"><inputCells r="B2" val="%d"/>'
            '<inputCells r="B3" val="%d"/></scenario>' % (name, comment if name == "Best" else "", values[0], values[1])
            for name, values in (("Best", best), ("Worst", worst)))
        zip_replace(path, data, lambda xml: after_sheet_data(xml, scenarios))
        zip_replace(path, summary, lambda xml: after_sheet_data(
            xml, '<dataConsolidate function="average" leftLabels="1" topLabels="1"><dataRefs count="2">'
                 '<dataRef ref="A1:B4" sheet="Q1"/><dataRef ref="A1:B4" sheet="Q2"/></dataRefs></dataConsolidate>'))
        names = ('<definedName name="_xlnm._FilterDatabase" localSheetId="0" hidden="1">Data!$A$1:$C$%d</definedName>'
                 '<definedName name="_xlnm.Criteria" localSheetId="0">Criteria!$A$1:$A$2</definedName>' % (rows + 1))

        def workbook(xml):
            if "</definedNames>" in xml:
                return xml.replace("</definedNames>", names + "</definedNames>", 1)
            return xml.replace("</sheets>", "</sheets><definedNames>%s</definedNames>" % names, 1)
        zip_replace(path, "xl/workbook.xml", workbook)


class Drawings:
    def __init__(self, book_type, formula_type):
        self.book_type = book_type
        self.formula_type = formula_type

    def build(self, rng, text, index):
        book = self.book_type()
        sheet = book.sheet("Drawings")
        for r in range(12):
            sheet.set(r, 0, rng.randint(1, 99))
        angle = rng.choice([30, 45, 60])
        fill, line = "%06X" % rng.randrange(0x1000000), "%06X" % rng.randrange(0x1000000)
        spec = {"angle": angle, "fill": fill, "line": line, "rtl": text.unique(2), "kind": rng.choice(["standard", "line", "curve"]),
                "texts": [text.unique(2) for _ in range(4)], "art": text.unique(2),
                "items": [text.unique(1) for _ in range(3)], "warp": rng.choice([("fontwork-wave", "textWave1"),
                                                                                 ("fontwork-arch-up-curve", "textArchUp"),
                                                                                 ("fontwork-inflate", "textInflate")])}
        data, w, h = png(rng)
        sheet.images.append({"data": data, "row": 14, "col": 0, "width": w, "height": h})
        book.patches = {"ods": lambda path: self.ods(path, spec), "xlsx": lambda path: self.xlsx(path, spec)}
        connector = {"standard": "Elbow", "line": "Straight", "curve": "Curved"}[spec["kind"]]
        probes = [
            ("ledger.objects.rotation", "ledger_objects_Describe", {"id": "Rotated"}, "Content.RotationDegrees", angle, None, "shape rotation"),
            ("ledger.objects.fliph", "ledger_objects_Describe", {"id": "Flipped"}, "Content.FlipHorizontal", True, None, "horizontal flip"),
            ("ledger.objects.flipv", "ledger_objects_Describe", {"id": "Flipped"}, "Content.FlipVertical", True, None, "vertical flip"),
            ("ledger.objects.fill", "ledger_objects_Describe", {"id": "Rotated"}, "Content.Style", fill, "icontains", "shape fill colour"),
            ("ledger.objects.line", "ledger_objects_Describe", {"id": "Flipped"}, "Content.Style", line, "icontains", "shape line colour"),
            ("ledger.objects.group", "ledger_objects_List", None, "[Id=Group].Type", "Group", "icontains", "shape group"),
            ("ledger.objects.groupchildren", "ledger_objects_Describe", {"id": "Group"}, "Content", spec["texts"][3], "contains", "text of a grouped shape"),
            ("ledger.objects.connector", "ledger_objects_List", None, "[Id=Link].Type", "Connector", "icontains", "connector"),
            ("ledger.objects.connectorkind", "ledger_objects_Describe", {"id": "Link"}, "Content.Shape", connector, None, "connector kind"),
            ("ledger.objects.connectorends", "ledger_objects_Describe", {"id": "Link"}, "Content.Start", "Rotated", "icontains", "connector glued to a shape"),
            ("ledger.objects.order", "ledger_objects_List", None, "0.Id", "Back", None, "z-order: the first object drawn"),
            ("ledger.objects.direction", "ledger_objects_Describe", {"id": "Arabic"}, "Content.Directions", "RightToLeft", "icontains", "right-to-left shape text"),
            ("ledger.objects.freeform", "ledger_objects_List", None, "[Id=Poly].Type", "Freeform", "icontains", "freeform polygon"),
            ("ledger.objects.fontwork", "ledger_objects_List", None, "[Id=Art].Type", "Fontwork", "icontains", "fontwork"),
            ("ledger.objects.fontworktext", "ledger_objects_Describe", {"id": "Art"}, "Content.Text", spec["art"], "contains", "fontwork text"),
            ("ledger.objects.list", "ledger_objects_Describe", {"id": "Listed"}, "Content.Lists", "numbered", "icontains", "numbered list in shape text"),
            ("ledger.objects.listtext", "ledger_objects_Describe", {"id": "Listed"}, "Content.Text", spec["items"][2], "contains", "list item text"),
        ]
        for pid, tool, args, path, wanted, compare, what in probes:
            book.probe(pid, tool, path, wanted, sheet="Drawings", args=args, compare=compare, location="Drawings", what=what,
                       tolerance=0.01 if pid == "ledger.objects.rotation" else None)
        book.probe("ledger.objects.media", "ledger_objects_List", "*.Kind", "Media", sheet="Drawings", compare="icontains",
                   location="Drawings", what="embedded sound", formats=["ods"])
        book.probe("ledger.objects.dimension", "ledger_objects_Describe", "Content.Dimension", None, sheet="Drawings",
                   args={"id": "Measure"}, compare="exists", location="Drawings", what="dimension line", formats=["ods"])
        return book, ("Drawn objects written as package XML in both formats: a rotated filled shape, a flipped shape with a "
                      "coloured line, a group of two shapes, a connector glued to two shapes, a shape behind the others and "
                      "right-to-left shape text, a freeform polygon, fontwork and a numbered list in shape text; an embedded sound "
                      "and a dimension line (ODS only).")

    def ods(self, path, spec):
        def shape(name, style, x, y, words, transform=None, mirror="", z=None, rtl=False):
            position = 'svg:x="%dmm" svg:y="%dmm"' % (x, y) if transform is None else 'draw:transform="%s"' % transform
            paragraph = '<text:p%s>%s</text:p>' % (' text:style-name="Prtl"' if rtl else "", words)
            return ('<draw:custom-shape draw:name="%s" draw:id="%s" xml:id="%s" draw:style-name="%s" svg:width="40mm" '
                    'svg:height="15mm" %s%s>%s<draw:enhanced-geometry draw:type="rectangle" svg:viewBox="0 0 21600 21600"%s/>'
                    '</draw:custom-shape>' % (name, name, name, style, position, ' draw:z-index="%d"' % z if z is not None else "",
                                              paragraph, mirror))
        radians = spec["angle"] * math.pi / 180
        texts = spec["texts"]

        def transform(xml):
            content = OdsContent(xml)
            content.styles(
                '<style:style style:name="grFill" style:family="graphic"><style:graphic-properties draw:fill="solid" '
                'draw:fill-color="#%s" draw:stroke="solid" svg:stroke-color="#000000"/></style:style>'
                '<style:style style:name="grLine" style:family="graphic"><style:graphic-properties draw:fill="none" '
                'draw:stroke="solid" svg:stroke-color="#%s" svg:stroke-width="0.5mm"/></style:style>'
                '<style:style style:name="grPlain" style:family="graphic"><style:graphic-properties draw:fill="solid" '
                'draw:fill-color="#DDDDDD"/></style:style>'
                '<style:style style:name="Prtl" style:family="paragraph"><style:paragraph-properties style:writing-mode="rl-tb"/>'
                '</style:style><text:list-style style:name="Lnum"><text:list-level-style-number text:level="1" '
                'style:num-format="1" style:num-suffix="."><style:list-level-properties text:space-before="0mm" '
                'text:min-label-width="5mm"/></text:list-level-style-number></text:list-style>' % (spec["fill"], spec["line"]))
            shapes = "".join([
                shape("Back", "grPlain", 50, 2, texts[0], z=0),
                shape("Rotated", "grFill", 0, 0, texts[1], transform="rotate(%.6f) translate(60mm 30mm)" % -radians, z=1),
                shape("Flipped", "grLine", 120, 30, texts[2], mirror=' draw:mirror-horizontal="true" draw:mirror-vertical="true"', z=2),
                '<draw:g draw:name="Group" draw:z-index="3">%s%s</draw:g>' % (
                    shape("Inner1", "grPlain", 60, 70, texts[0]), shape("Inner2", "grPlain", 110, 70, texts[3])),
                '<draw:connector draw:name="Link" draw:style-name="grLine" draw:type="%s" draw:start-shape="Rotated" '
                'draw:start-glue-point="1" draw:end-shape="Flipped" draw:end-glue-point="3" svg:x1="100mm" svg:y1="40mm" '
                'svg:x2="120mm" svg:y2="37mm" draw:z-index="4"><text:p/></draw:connector>' % spec["kind"],
                shape("Arabic", "grPlain", 60, 100, spec["rtl"], z=5, rtl=True),
                '<draw:frame draw:name="Sound" svg:width="10mm" svg:height="10mm" svg:x="5mm" svg:y="110mm" draw:z-index="6">'
                '<draw:plugin xlink:href="Media/tone.wav" xlink:type="simple" xlink:show="embed" xlink:actuate="onLoad" '
                'draw:mime-type="audio/wav"/></draw:frame>',
                '<draw:polygon draw:name="Poly" draw:style-name="grPlain" svg:x="5mm" svg:y="130mm" svg:width="30mm" '
                'svg:height="20mm" svg:viewBox="0 0 3000 2000" draw:points="0,2000 1500,0 3000,2000" draw:z-index="7"><text:p/>'
                '</draw:polygon>',
                '<draw:measure draw:name="Measure" draw:style-name="grLine" svg:x1="50mm" svg:y1="150mm" svg:x2="110mm" '
                'svg:y2="150mm" draw:z-index="8"><text:p/></draw:measure>',
                '<draw:custom-shape draw:name="Art" draw:style-name="grPlain" svg:width="50mm" svg:height="15mm" svg:x="120mm" '
                'svg:y="130mm" draw:z-index="9"><text:p>%s</text:p><draw:enhanced-geometry svg:viewBox="0 0 21600 21600" '
                'draw:text-path="true" draw:type="%s"/></draw:custom-shape>' % (spec["art"], spec["warp"][0]),
                '<draw:custom-shape draw:name="Listed" draw:style-name="grPlain" svg:width="40mm" svg:height="25mm" '
                'svg:x="120mm" svg:y="160mm" draw:z-index="10"><text:list text:style-name="Lnum">%s</text:list>'
                '<draw:enhanced-geometry draw:type="rectangle" svg:viewBox="0 0 21600 21600"/></draw:custom-shape>' % "".join(
                    '<text:list-item><text:p>%s</text:p></text:list-item>' % item for item in spec["items"]),
            ])
            content.table_start("Drawings", "<table:shapes>%s</table:shapes>" % shapes)
            return content.xml
        zip_replace(path, "content.xml", transform)
        zip_add(path, {"Media/tone.wav": (wave(), "audio/wav")})

    def xlsx(self, path, spec):
        texts = spec["texts"]

        def anchor(row, col, body):
            return ('<xdr:twoCellAnchor editAs="oneCell"><xdr:from><xdr:col>%d</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>%d</xdr:row>'
                    '<xdr:rowOff>0</xdr:rowOff></xdr:from><xdr:to><xdr:col>%d</xdr:col><xdr:colOff>0</xdr:colOff><xdr:row>%d</xdr:row>'
                    '<xdr:rowOff>0</xdr:rowOff></xdr:to>%s<xdr:clientData/></xdr:twoCellAnchor>' % (col, row, col + 3, row + 2, body))

        def fill(hex_):
            return '<a:solidFill><a:srgbClr val="%s"/></a:solidFill>' % hex_

        def sp(id_, name, words, xfrm="", fill_="", line="", rtl=False, offset=(0, 0)):
            return ('<xdr:sp macro="" textlink=""><xdr:nvSpPr><xdr:cNvPr id="%d" name="%s"/><xdr:cNvSpPr/></xdr:nvSpPr><xdr:spPr>'
                    '<a:xfrm%s><a:off x="%d" y="%d"/><a:ext cx="1440000" cy="540000"/></a:xfrm><a:prstGeom prst="rect"><a:avLst/>'
                    '</a:prstGeom>%s%s</xdr:spPr><xdr:txBody><a:bodyPr/><a:lstStyle/><a:p>%s<a:r><a:t>%s</a:t></a:r></a:p></xdr:txBody>'
                    '</xdr:sp>' % (id_, name, xfrm, offset[0], offset[1], fill_, line, '<a:pPr rtl="1"/>' if rtl else "", words))
        connector = {"standard": "bentConnector3", "line": "straightConnector1", "curve": "curvedConnector3"}[spec["kind"]]
        anchors = "".join([
            anchor(1, 4, sp(101, "Back", texts[0], fill_=fill("DDDDDD"))),
            anchor(4, 1, sp(102, "Rotated", texts[1], xfrm=' rot="%d"' % (spec["angle"] * 60000), fill_=fill(spec["fill"]))),
            anchor(4, 8, sp(103, "Flipped", texts[2], xfrm=' flipH="1" flipV="1"', fill_="<a:noFill/>",
                            line='<a:ln w="18000">%s</a:ln>' % fill(spec["line"]))),
            anchor(10, 4, '<xdr:grpSp><xdr:nvGrpSpPr><xdr:cNvPr id="104" name="Group"/><xdr:cNvGrpSpPr/></xdr:nvGrpSpPr><xdr:grpSpPr>'
                          '<a:xfrm><a:off x="0" y="0"/><a:ext cx="3240000" cy="540000"/><a:chOff x="0" y="0"/>'
                          '<a:chExt cx="3240000" cy="540000"/></a:xfrm></xdr:grpSpPr>%s%s</xdr:grpSp>' % (
                              sp(105, "Inner1", texts[0], fill_=fill("DDDDDD")),
                              sp(106, "Inner2", texts[3], fill_=fill("DDDDDD"), offset=(1800000, 0)))),
            anchor(6, 4, '<xdr:cxnSp macro=""><xdr:nvCxnSpPr><xdr:cNvPr id="107" name="Link"/><xdr:cNvCxnSpPr>'
                         '<a:stCxn id="102" idx="3"/><a:endCxn id="103" idx="1"/></xdr:cNvCxnSpPr></xdr:nvCxnSpPr><xdr:spPr>'
                         '<a:xfrm><a:off x="0" y="0"/><a:ext cx="1440000" cy="360000"/></a:xfrm><a:prstGeom prst="%s"><a:avLst/>'
                         '</a:prstGeom><a:ln w="12700">%s</a:ln></xdr:spPr></xdr:cxnSp>' % (connector, fill(spec["line"]))),
            anchor(13, 4, sp(108, "Arabic", spec["rtl"], fill_=fill("DDDDDD"), rtl=True)),
            anchor(16, 0, '<xdr:sp macro="" textlink=""><xdr:nvSpPr><xdr:cNvPr id="109" name="Poly"/><xdr:cNvSpPr/></xdr:nvSpPr>'
                          '<xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="1080000" cy="720000"/></a:xfrm><a:custGeom><a:avLst/>'
                          '<a:gdLst/><a:ahLst/><a:cxnLst/><a:rect l="0" t="0" r="r" b="b"/><a:pathLst><a:path w="3000" h="2000">'
                          '<a:moveTo><a:pt x="0" y="2000"/></a:moveTo><a:lnTo><a:pt x="1500" y="0"/></a:lnTo><a:lnTo><a:pt x="3000" '
                          'y="2000"/></a:lnTo><a:close/></a:path></a:pathLst></a:custGeom>%s</xdr:spPr></xdr:sp>' % fill("DDDDDD")),
            anchor(16, 8, '<xdr:sp macro="" textlink=""><xdr:nvSpPr><xdr:cNvPr id="110" name="Art"/><xdr:cNvSpPr txBox="1"/>'
                          '</xdr:nvSpPr><xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="1800000" cy="540000"/></a:xfrm>'
                          '<a:prstGeom prst="rect"><a:avLst/></a:prstGeom><a:noFill/></xdr:spPr><xdr:txBody><a:bodyPr wrap="none">'
                          '<a:prstTxWarp prst="%s"><a:avLst/></a:prstTxWarp><a:normAutofit/></a:bodyPr><a:lstStyle/><a:p><a:r>'
                          '<a:t>%s</a:t></a:r></a:p></xdr:txBody></xdr:sp>' % (spec["warp"][1], spec["art"])),
            anchor(20, 8, '<xdr:sp macro="" textlink=""><xdr:nvSpPr><xdr:cNvPr id="111" name="Listed"/><xdr:cNvSpPr/></xdr:nvSpPr>'
                          '<xdr:spPr><a:xfrm><a:off x="0" y="0"/><a:ext cx="1440000" cy="900000"/></a:xfrm><a:prstGeom prst="rect">'
                          '<a:avLst/></a:prstGeom>%s</xdr:spPr><xdr:txBody><a:bodyPr/><a:lstStyle/>%s</xdr:txBody></xdr:sp>' % (
                              fill("DDDDDD"), "".join('<a:p><a:pPr marL="228600" indent="-228600"><a:buFont typeface="+mj-lt"/>'
                                                      '<a:buAutoNum type="arabicPeriod"/></a:pPr><a:r><a:t>%s</a:t></a:r></a:p>' % item
                                                      for item in spec["items"]))),
        ])

        def drawing(xml):
            root = re.search(r"<(?:xdr:)?wsDr\b[^>]*>", xml).group(0)
            body = anchors
            if not root.startswith("<xdr:"):
                body = body.replace("xdr:", "")
            declared = root
            for prefix, uri in (("xdr", "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing"),
                                ("a", "http://schemas.openxmlformats.org/drawingml/2006/main")):
                if "xmlns:%s=" % prefix not in declared and (prefix != "xdr" or root.startswith("<xdr:")):
                    declared = declared[:-1] + ' xmlns:%s="%s">' % (prefix, uri)
            return xml.replace(root, declared + body, 1)
        zip_replace(path, "xl/drawings/drawing1.xml", drawing)


class ViewSettings:
    def __init__(self, book_type, formula_type):
        self.book_type = book_type
        self.formula_type = formula_type

    def build(self, rng, text, index):
        book = self.book_type()
        sheet = book.sheet("View")
        values = [rng.randint(1, 99) for _ in range(5)]
        for r, value in enumerate(values, start=1):
            sheet.set(r, 0, value)
        sheet.set(0, 0, text.title())
        sheet.set(6, 0, self.formula_type("=SUM(A2:A6)", float(sum(values))))
        sheet.show_formulas = True
        book.headers = False
        book.sheet_tabs = False
        book.probe("ledger.view.formulas", "ledger_cells_Sheet", "ShowFormulas", True, sheet="View", location="View",
                   what="formulas shown instead of their results")
        book.probe("ledger.view.headers", "ledger_cells_Sheet", "Headers", False, sheet="View", location="View",
                   what="row and column headers hidden")
        book.probe("ledger.view.sheettabs", "ledger_cells_Sheet", "SheetTabs", False, sheet="View", location="View",
                   what="sheet tabs hidden")
        return book, ("View settings saved in the file: formulas shown on the View sheet, row and column headers hidden "
                      "and sheet tabs hidden (XLSX sheetView and workbookView attributes, ODS view settings).")


def builders(book_type, formula_type):
    return {"data-tools": DataTools(book_type, formula_type).build, "drawings": Drawings(book_type, formula_type).build,
            "view-settings": ViewSettings(book_type, formula_type).build}


def pivot_chart_ods(path, pivot_rows, products):
    last = chr(ord("A") + len(products))
    chart = (
        '<?xml version="1.0" encoding="UTF-8"?><office:document-content '
        'xmlns:office="urn:oasis:names:tc:opendocument:xmlns:office:1.0" '
        'xmlns:chart="urn:oasis:names:tc:opendocument:xmlns:chart:1.0" '
        'xmlns:table="urn:oasis:names:tc:opendocument:xmlns:table:1.0" '
        'xmlns:svg="urn:oasis:names:tc:opendocument:xmlns:svg-compatible:1.0" '
        'xmlns:loext="urn:org:documentfoundation:names:experimental:office:xmlns:loext:1.0" office:version="1.3">'
        '<office:body><office:chart><chart:chart chart:class="chart:bar" svg:width="12cm" svg:height="8cm" '
        'loext:data-pilot-source="DataPilot1"><chart:plot-area table:cell-range-address="Pivot.A2:Pivot.%s%d">'
        '<chart:axis chart:dimension="x" chart:name="primary-x"/><chart:axis chart:dimension="y" chart:name="primary-y"/>%s'
        '</chart:plot-area></chart:chart></office:chart></office:body></office:document-content>' % (
            last, pivot_rows, "".join(
                '<chart:series chart:values-cell-range-address="Pivot.%s3:Pivot.%s%d" chart:label-cell-address="Pivot.%s2"/>'
                % (chr(ord("B") + i), chr(ord("B") + i), pivot_rows - 1, chr(ord("B") + i)) for i in range(len(products)))))

    def transform(xml):
        content = OdsContent(xml)
        content.table_start("Pivot", '<table:shapes><draw:frame draw:name="PivotChart" svg:width="120mm" svg:height="80mm" '
                                     'svg:x="120mm" svg:y="5mm" draw:z-index="0"><draw:object xlink:href="./PivotChart" '
                                     'xlink:type="simple" xlink:show="embed" xlink:actuate="onLoad"/></draw:frame></table:shapes>')
        return content.xml
    zip_replace(path, "content.xml", transform)
    zip_add(path, {"PivotChart/": (b"", "application/vnd.oasis.opendocument.chart"),
                   "PivotChart/content.xml": (chart.encode(), "text/xml")})


def pivot_calculated_field_xlsx(path):
    import zipfile
    with zipfile.ZipFile(path) as package:
        names = package.namelist()
    cache = next(name for name in names if re.match(r"xl/pivotCache/pivotCacheDefinition\d+\.xml$", name))
    table = next(name for name in names if re.match(r"xl/pivotTables/pivotTable\d+\.xml$", name))
    position = {}

    def counted(xml, element, addition):
        match = re.search(r'<%s count="(\d+)"' % element, xml)
        count = int(match.group(1))
        xml = xml.replace(match.group(0), '<%s count="%d"' % (element, count + 1), 1)
        return xml.replace("</%s>" % element, addition + "</%s>" % element, 1), count

    def cache_definition(xml):
        xml, position["field"] = counted(xml, "cacheFields",
                                         '<cacheField name="Price" numFmtId="0" formula="Revenue/Units" databaseField="0"/>')
        return xml

    def table_definition(xml):
        xml, _ = counted(xml, "pivotFields", '<pivotField dataField="1" showAll="0"/>')
        xml, _ = counted(xml, "dataFields", '<dataField name="Sum of Price" fld="%d" baseField="0" baseItem="0"/>' % position["field"])
        if '<field x="-2"/>' not in xml:
            xml, _ = counted(xml, "colFields", '<field x="-2"/>')
        return xml

    zip_replace(path, cache, cache_definition)
    zip_replace(path, table, table_definition)
