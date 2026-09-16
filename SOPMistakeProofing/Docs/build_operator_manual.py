from pathlib import Path
from datetime import datetime

from docx import Document
from docx.enum.section import WD_SECTION
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT, WD_CELL_VERTICAL_ALIGNMENT
from docx.shared import Inches, Pt, RGBColor
from docx.oxml import OxmlElement
from docx.oxml.ns import qn


ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Docs" / "SOP拉铆动作防错系统_现场调试操作手册_详细版.docx"
ASSET = ROOT / "Docs" / "manual_flow.png"


def set_cell_shading(cell, fill):
    """设置表格单元格底色，统一手册的表头和提示色。"""
    tc_pr = cell._tc.get_or_add_tcPr()
    shd = tc_pr.find(qn("w:shd"))
    if shd is None:
        shd = OxmlElement("w:shd")
        tc_pr.append(shd)
    shd.set(qn("w:fill"), fill)


def set_cell_margins(cell, top=80, start=120, bottom=80, end=120):
    """设置表格内边距，避免现场打印时文字贴边。"""
    tc = cell._tc
    tc_pr = tc.get_or_add_tcPr()
    tc_mar = tc_pr.first_child_found_in("w:tcMar")
    if tc_mar is None:
        tc_mar = OxmlElement("w:tcMar")
        tc_pr.append(tc_mar)
    for side, value in (("top", top), ("start", start), ("bottom", bottom), ("end", end)):
        node = tc_mar.find(qn(f"w:{side}"))
        if node is None:
            node = OxmlElement(f"w:{side}")
            tc_mar.append(node)
        node.set(qn("w:w"), str(value))
        node.set(qn("w:type"), "dxa")


def set_repeat_table_header(row):
    """让跨页表格重复显示表头，便于现场翻页核对。"""
    tr_pr = row._tr.get_or_add_trPr()
    tbl_header = OxmlElement("w:tblHeader")
    tbl_header.set(qn("w:val"), "true")
    tr_pr.append(tbl_header)


def add_page_number(paragraph):
    """向页脚插入 Word 动态页码字段。"""
    run = paragraph.add_run()
    fld_char1 = OxmlElement("w:fldChar")
    fld_char1.set(qn("w:fldCharType"), "begin")
    instr = OxmlElement("w:instrText")
    instr.set(qn("xml:space"), "preserve")
    instr.text = "PAGE"
    fld_char2 = OxmlElement("w:fldChar")
    fld_char2.set(qn("w:fldCharType"), "end")
    run._r.append(fld_char1)
    run._r.append(instr)
    run._r.append(fld_char2)


def add_table(doc, headers, rows, widths=None):
    """插入带统一样式的业务表格；仅用于字段、步骤或故障等真正的表格数据。"""
    table = doc.add_table(rows=1, cols=len(headers))
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    table.style = "Table Grid"
    hdr = table.rows[0]
    set_repeat_table_header(hdr)
    for i, text in enumerate(headers):
        cell = hdr.cells[i]
        cell.text = str(text)
        set_cell_shading(cell, "E8EEF5")
        set_cell_margins(cell)
        cell.vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
        for run in cell.paragraphs[0].runs:
            run.bold = True
            run.font.color.rgb = RGBColor(11, 37, 69)
    for row in rows:
        cells = table.add_row().cells
        for i, value in enumerate(row):
            cells[i].text = str(value)
            set_cell_margins(cells[i])
            cells[i].vertical_alignment = WD_CELL_VERTICAL_ALIGNMENT.CENTER
    if widths:
        for row in table.rows:
            for i, width in enumerate(widths):
                row.cells[i].width = Inches(width)
    doc.add_paragraph()
    return table


def add_callout(doc, title, text, fill="F4F6F9", color="0B2545"):
    """插入现场提示框，突出安全、边界和不可误判事项。"""
    table = doc.add_table(rows=1, cols=1)
    table.alignment = WD_TABLE_ALIGNMENT.CENTER
    cell = table.cell(0, 0)
    set_cell_shading(cell, fill)
    set_cell_margins(cell, top=120, start=160, bottom=120, end=160)
    p = cell.paragraphs[0]
    r = p.add_run(title + "：")
    r.bold = True
    r.font.color.rgb = RGBColor.from_string(color)
    p.add_run(text)
    doc.add_paragraph()


def add_bullets(doc, items, level=0):
    """添加操作要点列表，统一使用 Word 原生项目符号。"""
    for item in items:
        p = doc.add_paragraph(style="List Bullet" if level == 0 else "List Bullet 2")
        p.add_run(item)


def add_numbered(doc, items):
    """添加有顺序的现场操作步骤。"""
    for item in items:
        p = doc.add_paragraph(style="List Number")
        p.add_run(item)


def make_flow_image():
    """生成不含敏感信息的流程示意图，用于帮助现场人员理解信号与算法关系。"""
    from PIL import Image, ImageDraw, ImageFont
    image = Image.new("RGB", (1500, 560), "white")
    draw = ImageDraw.Draw(image)
    font_path = "C:/Windows/Fonts/msyh.ttc"
    title = ImageFont.truetype(font_path, 28)
    body = ImageFont.truetype(font_path, 22)
    draw.text((40, 25), "SOP动作防错系统：PLC—相机—算法—结果流程（示意）", fill="#0B2545", font=title)
    boxes = [
        (40, 170, 300, 360, "PLC1 / PLC2\nStartWork边沿\nCarModel"),
        (390, 170, 650, 360, "相机组启动\nCAM1+CAM2\n或 CAM3+CAM4"),
        (740, 170, 1010, 360, "解码与抽帧\n约200 ms采样\n最新帧缓冲"),
        (1100, 170, 1460, 360, "AIDT + ROI映射\n枪嘴/关键点/孔位\nSOP状态机与融合"),
    ]
    for x1, y1, x2, y2, text in boxes:
        draw.rounded_rectangle((x1, y1, x2, y2), radius=18, fill="#E8EEF5", outline="#2E74B5", width=3)
        lines = text.split("\n")
        for idx, line in enumerate(lines):
            bbox = draw.textbbox((0, 0), line, font=body)
            draw.text(((x1+x2-bbox[2])/2, y1+38+idx*43), line, fill="#0B2545", font=body)
    for start, end in [((300, 265), (390, 265)), ((650, 265), (740, 265)), ((1010, 265), (1100, 265))]:
        draw.line((*start, *end), fill="#2E74B5", width=5)
        x = end[0] - 14
        draw.polygon([(x, end[1]-10), (end[0], end[1]), (x, end[1]+10)], fill="#2E74B5")
    draw.text((500, 430), "结束信号 → 周期收口 → OK / NG / Invalid（Invalid不等同于普通NG）", fill="#9B1C1C", font=body)
    image.save(ASSET)


def configure_document(doc):
    """配置页面、字体、标题层级、页眉页脚和基础段落样式。"""
    sec = doc.sections[0]
    sec.top_margin = Inches(1)
    sec.bottom_margin = Inches(0.75)
    sec.left_margin = Inches(1)
    sec.right_margin = Inches(1)
    styles = doc.styles
    normal = styles["Normal"]
    normal.font.name = "Calibri"
    normal._element.rPr.rFonts.set(qn("w:eastAsia"), "微软雅黑")
    normal.font.size = Pt(10.5)
    normal.paragraph_format.space_after = Pt(6)
    normal.paragraph_format.line_spacing = 1.25
    for name, size, color, before, after in [
        ("Heading 1", 16, "2E74B5", 18, 10),
        ("Heading 2", 13, "2E74B5", 14, 7),
        ("Heading 3", 11.5, "1F4D78", 10, 5),
    ]:
        st = styles[name]
        st.font.name = "Calibri"
        st._element.rPr.rFonts.set(qn("w:eastAsia"), "微软雅黑")
        st.font.size = Pt(size)
        st.font.bold = True
        st.font.color.rgb = RGBColor.from_string(color)
        st.paragraph_format.space_before = Pt(before)
        st.paragraph_format.space_after = Pt(after)
    header = sec.header.paragraphs[0]
    header.text = "SOP拉铆动作防错系统  |  现场调试操作手册"
    header.alignment = WD_ALIGN_PARAGRAPH.RIGHT
    header.runs[0].font.size = Pt(8)
    header.runs[0].font.color.rgb = RGBColor(100, 100, 100)
    footer = sec.footer.paragraphs[0]
    footer.alignment = WD_ALIGN_PARAGRAPH.CENTER
    footer.add_run("内部调试资料 · 当前工程版本 · 第 ")
    add_page_number(footer)
    footer.add_run(" 页")


def build():
    """构建现场调试操作手册 DOCX，并写入工程 Docs 目录。"""
    make_flow_image()
    doc = Document()
    configure_document(doc)

    # 封面
    for _ in range(4):
        doc.add_paragraph()
    p = doc.add_paragraph()
    p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run("SOP 拉铆动作防错系统")
    r.font.size = Pt(24); r.bold = True; r.font.color.rgb = RGBColor(11, 37, 69)
    p = doc.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = p.add_run("现场调试操作手册"); r.font.size = Pt(21); r.bold = True; r.font.color.rgb = RGBColor(46, 116, 181)
    doc.add_paragraph()
    p = doc.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.add_run("适用对象：现场调试、设备工程、视觉维护和生产支持人员").font.size = Pt(12)
    p = doc.add_paragraph(); p.alignment = WD_ALIGN_PARAGRAPH.CENTER
    p.add_run("版本基线：当前工程代码版本 · 编制日期：2026年8月").font.size = Pt(11)
    doc.add_page_break()

    doc.add_heading("1. 手册说明", level=1)
    doc.add_paragraph("本手册用于指导现场人员完成软件启动、项目/参数检查、相机与PLC联调、同步抓拍与录像、双相机组离线检测、在线运行观察、结果判定和常见故障处理。内容以当前工程代码和菜单为准；现场实际IP、账号、模型服务地址、机构安全规程和PLC程序优先级高于本文示例。")
    add_callout(doc, "重要边界", "同步抓拍/录像采用两路SDK并行调用并使用同一批次时间戳，可显著减少软件发起时间差，但不等价于硬件触发、外部时钟同步、PTP或相机曝光级同步。若项目要求帧级同步，必须另行确认硬件触发方案。", "FFF4E5", "7A5A00")
    add_table(doc, ["项目", "说明"], [
        ("软件形态", "Windows WinForms工业视觉软件，支持在线相机/PLC和离线媒体检测"),
        ("在线模式", "连接真实相机和PLC；PLC工件开始信号驱动相机组和检测周期"),
        ("离线模式", "使用本地图片/视频，不依赖PLC；用于模型、ROI、流程和算法联调"),
        ("相机分组", "工件A：CAM1+CAM2；工件B：CAM3+CAM4"),
        ("结果状态", "OK、NG、Invalid；Invalid表示证据不足/不可判定，不应直接当作普通NG"),
    ], [1.3, 5.1])

    doc.add_heading("2. 系统总体逻辑", level=1)
    doc.add_paragraph("系统将PLC工件周期、两路相机证据和AIDT/SOP算法串成一个检测闭环。现场调试时建议先离线验证，再验证相机在线链路，最后接入PLC信号。")
    doc.add_picture(str(ASSET), width=Inches(6.5))
    # 为流程图写入替代文字，便于无障碍阅读和文档审计。
    picture = doc.inline_shapes[-1]
    picture._inline.docPr.set("descr", "PLC、双相机组、解码抽帧、AIDT算法和结果状态之间的流程示意图")
    picture._inline.docPr.set("title", "系统总体流程示意图")
    last = doc.paragraphs[-1]; last.alignment = WD_ALIGN_PARAGRAPH.CENTER
    doc.add_paragraph("图2-1  PLC—相机—算法—结果流程示意图（根据当前软件逻辑绘制）").alignment = WD_ALIGN_PARAGRAPH.CENTER
    add_table(doc, ["对象", "当前软件对应关系", "现场理解"], [
        ("PLC1 / 工件A", "StartWork触发CAM1+CAM2", "第一组工件/工位开始"),
        ("PLC2 / 工件B", "StartWork触发CAM3+CAM4", "第二组工件/工位开始"),
        ("相机采集", "登录与预览分离；开始检测或PLC开始时启动预览", "程序启动不代表已经在采集视频"),
        ("算法", "AIDT目标/关键点 + ROI映射 + SOP状态机 + 双相机证据融合", "位置证据、动作证据和步骤顺序共同决定结果"),
        ("周期结束", "EndWork后收口当前工件周期", "结束信号到达后再看最终结果和日志"),
    ], [1.4, 3.1, 1.9])

    doc.add_heading("3. 上电前与启动前检查", level=1)
    add_bullets(doc, [
        "确认人员已遵守现场设备安全规程，机械手、拉铆枪、气源和工装处于允许调试的安全状态；修改参数或模型时不要让设备在自动动作中运行。",
        "确认工控机时间、磁盘空间、显示器和网络连接正常；录像/抓拍会写入本机Media目录，磁盘不足会导致媒体失败。",
        "确认四路相机的供电、网线、IP和SDK运行库已准备；相机可登录不代表已经开始预览。",
        "确认PLC1/PLC2的IP、端口、机架、槽号与PLC程序一致；默认通信端口为102，具体以现场配置为准。",
        "确认AIDT服务/模型、项目、动作步骤、参考点和孔位ROI已准备；不要在未确认版本的情况下替换模型文件。",
        "首次调试优先选择离线模式和已有样本视频，完成算法与ROI检查后再切在线模式。",
    ])
    doc.add_heading("4. 软件启动与界面认识", level=1)
    add_numbered(doc, [
        "双击软件EXE，等待主窗体和日志区出现；启动阶段主要完成项目加载、配置读取和已启用相机登录。",
        "查看状态栏/日志：应能区分相机登录、PLC连接、预览、检测和离线播放状态。若仅显示已登录，不要误以为已开始采集。",
        "确认顶部菜单包含“项目管理、行为编辑、相机操作、数据统计、参数设置”等入口。",
        "进入“参数设置”前先停止检测和设备动作；现场联调完成后保存配置，并记录项目名称和版本。",
    ])
    add_callout(doc, "推荐顺序", "项目加载 → 离线双视频 → 在线相机预览 → 同步抓拍/录像 → PLC开始/结束信号 → 结果统计。按此顺序可以把算法、采集、通讯和机械动作问题分开定位。")

    doc.add_heading("5. 参数设置与项目准备", level=1)
    doc.add_paragraph("“参数设置”左侧树包含运行模式、PLC通讯、相机等配置对象，右侧属性区显示当前对象的属性。修改后应保存项目，并重新启动或按现场软件提示使配置生效。")
    doc.add_heading("5.1 运行模式", level=2)
    add_table(doc, ["模式", "用途", "PLC/相机行为"], [
        ("在线模式", "现场真实设备联调和生产", "连接真实相机/PLC；工件开始信号驱动对应相机组"),
        ("离线模式", "样本视频、图片、ROI和算法验证", "使用本地文件；不依赖PLC，不应据此宣称现场闭环已验证"),
    ], [1.2, 2.5, 2.7])
    doc.add_heading("5.2 相机组与拓扑", level=2)
    add_table(doc, ["组别", "相机", "对应PLC", "典型用途"], [
        ("A", "CAM1 + CAM2", "PLC1", "工件A/第一工位双视角"),
        ("B", "CAM3 + CAM4", "PLC2", "工件B/第二工位双视角"),
    ], [0.7, 1.5, 1.0, 3.3])
    add_callout(doc, "成对原则", "当前菜单已取消单独视频检测、单独抓拍和单独录像入口。涉及视频检测、抓拍或录像时，必须选择一整组双相机；任一路未在线时，软件会阻止该组同步媒体操作。", "FFF4E5", "7A5A00")
    doc.add_heading("5.3 PLC参数", level=2)
    doc.add_paragraph("下表是当前模型中的默认地址示例。现场若已由设备工程师改过地址，以项目配置和PLC程序为准，不要直接把示例值写回设备。")
    add_table(doc, ["字段", "默认值/地址", "作用"], [
        ("启用", "Enabled", "是否建立该PLC连接"),
        ("通信", "IP、102、Rack 0、Slot 1", "S7通信基本参数"),
        ("轮询周期", "200 ms", "PLC信号轮询间隔"),
        ("开始信号", "DB500.22.0", "工件周期开始边沿"),
        ("结束信号", "DB500.22.1", "工件周期结束边沿"),
        ("车型", "CarModel", "开始周期时读取车型/项目选择"),
        ("枪1索引/状态", "DB500.26 / DB500.28", "预留的枪1过程字段"),
        ("枪2索引/状态", "DB500.30 / DB500.32", "预留的枪2过程字段"),
        ("结果/有效/就绪", "DB500.50 / DB500.51.0 / DB500.51.1", "预留的结果回写和就绪字段"),
    ], [1.4, 2.3, 2.7])
    add_callout(doc, "当前版本边界", "当前轮询逻辑已实际用于开始/结束信号边沿和车型读取；枪索引、枪状态、结果回写、结果有效和视觉就绪字段属于配置/扩展接口，现场必须结合实际软件版本和PLC程序确认是否已接入，不要仅凭地址表宣称闭环完成。", "FDECEC", "9B1C1C")

    doc.add_heading("5.4 现场必须掌握：SOP顺序/配方配置", level=2)
    doc.add_paragraph("SOP配方不是在“参数设置”里输入一串数字，而是在主界面点击“行为编辑”进入“AIDT孔位映射与ROI编辑”窗口，逐个建立孔位、选择通路、设置顺序、配置参考图和每台相机的ROI。保存后，这套动作列表才会成为当前项目的检测配方。")
    doc.add_heading("5.4.1 新建一个SOP孔位（推荐现场操作顺序）", level=3)
    add_numbered(doc, [
        "停止在线检测，确认当前没有工件周期；点击主菜单“行为编辑”。",
        "点击“新增孔位(A)”。右侧“行为内容编辑”出现新步骤，左侧列表增加一行。",
        "在“孔位名称”输入现场工艺名称，例如“左侧第1孔”或“P01”；名称必须唯一且便于在日志中追溯。",
        "在“通路”选择通路1或通路2。通路1/通路2是并行SOP分组，不是相机编号；同一工艺支路的孔位要放在同一通路。",
        "点击“加载参考图”，选择该相机看到的清晰静态参考图。参考图应包含工件定位特征和待检孔位，不能用模糊、遮挡或动作中的图片。",
        "在“相机视角”选择CAM1、CAM2、CAM3或CAM4；对当前孔位实际可见的相机逐台配置。",
        "点击“设置4个基准点”，按提示依次点击左上、右上、右下、左下四个工件基准点；四点顺序不能颠倒。完成后状态应提示四个基准点已设置。",
        "在参考图上选择左侧孔位列表中的当前孔位，然后在图中单击孔中心/标记中心，形成该孔ROI；确认右侧ROI坐标、宽、高已出现。",
        "设置“最小角度、最大角度、最短停留(ms)”；输入完成后点击“保存孔位(S)”。软件会校验角度范围和ROI是否存在。",
        "切换到另一台能看到该孔的相机，重复参考图、基准点和ROI配置；不可见的相机不要强行画ROI，可保持该相机观察禁用。",
        "回到左侧列表，确认该行“ROI”显示已确认，再点击顶部“保存”。保存后再打开一次行为编辑，确认数据仍在。",
    ])
    add_callout(doc, "保存失败时怎么处理", "若提示“请输入孔位名称”，补齐孔位名称；若提示“请加载参考图并框选当前孔位ROI”，先加载参考图并在图中完成ROI；若提示允许角度最小值不能大于最大值，检查两个角度输入框。没有完成有效ROI的孔位不能作为可判定步骤保存。", "FFF4E5", "7A5A00")
    doc.add_heading("5.4.2 调整SOP顺序和通路", level=3)
    add_numbered(doc, [
        "在左侧孔位列表单击要调整的行；不要直接修改列表中的序号文本。",
        "点击“映射号上移”或“映射号下移”，每点击一次移动一步；软件会自动重新计算步骤序号和通路内顺序。",
        "调整后检查“序号、通路、AIDT映射序号、孔位名称”四列，确认工艺顺序与现场作业指导书一致。",
        "需要删除时点击“删除孔位”，删除后立即检查前后步骤是否仍连续；误删前建议先导出/备份项目目录。",
        "“清除所有孔位”会清空当前项目全部SOP数据并立即保存，只有在确认需要重做整套配方时使用。",
    ])
    add_table(doc, ["界面字段/按钮", "现场怎么填/怎么用", "对检测的影响"], [
        ("步骤序号", "由保存和上移/下移自动整理，不手工跳号", "全局显示顺序"),
        ("通路", "同一并行支路填同一通路；常用1或2", "决定并行SOP分组"),
        ("AIDT映射序号", "由通路内顺序自动整理", "算法按通路内顺序关联孔位"),
        ("孔位名称", "填写工艺可读名称，建议P01/P02或左右位置", "日志、结果和统计中的追溯名称"),
        ("最小/最大角度", "按枪嘴进入孔位时允许的工具角度范围填写", "超出范围时该步骤可能不成立"),
        ("最短停留(ms)", "工具在有效ROI内需要保持的最短时间", "影响步骤完成与超时计算；过大易导致漏判"),
        ("全局ROI扩散像素(N)", "在窗口左下统一设置；调整会影响本项目全部孔位", "以标记中心扩张ROI，不是单孔独立值"),
        ("保存孔位(S)", "保存当前编辑孔位和当前相机ROI", "未点击不会写入当前列表"),
        ("保存", "保存整套SOP、参考图路径、基准点和全局ROI", "保存后运行时才使用新配方"),
    ], [1.5, 3.3, 1.6])
    doc.add_heading("5.4.3 一套新配方的验收方法", level=3)
    add_numbered(doc, [
        "从第一步到最后一步逐行检查：名称、通路、顺序、启用状态和ROI状态均正确。",
        "每个启用孔位至少有一台实际可见相机显示ROI已确认；双视角项目应分别检查CAM1/CAM2或CAM3/CAM4。",
        "用一段包含完整动作的双视频离线检测，观察工具进入P01后是否推进到P02；不要只看最终OK。",
        "用一段故意跳步或漏孔样本，确认能产生NG；用遮挡/无框样本，确认系统倾向Invalid而不是伪造NG。",
        "验收通过后复制项目配置作为备份，并在调试记录中填写配方名称、孔位数量、模型版本和日期。",
    ])

    doc.add_heading("5.5 参数设置逐项解释", level=2)
    doc.add_heading("5.5.1 生产参数", level=3)
    add_table(doc, ["属性名", "建议理解", "调整原则"], [
        ("在线抽帧间隔(ms)", "每台相机送入推理队列的最小间隔，默认200ms", "数值越小CPU/AIDT压力越大；先保持200ms，只有丢动作且性能足够时再评估"),
        ("孔位ROI扩散像素", "所有孔位从标记中心向外统一扩大的像素半径，默认30", "ROI太小易漏检，太大易把相邻区域/错误工具纳入；修改后要复测全部孔位"),
        ("是否保存", "是否保存检测图像", "现场追溯要求通常开启；磁盘紧张时先按保留天数清理"),
        ("保存路径", "检测图像写入目录", "使用本机可写目录；不要填移动盘或临时网络盘作为唯一证据"),
        ("保存时效(天)", "检测图像保留天数", "按质量追溯周期填写，修改后确认磁盘空间"),
    ], [1.8, 2.8, 1.8])
    doc.add_heading("5.5.2 相机参数", level=3)
    add_table(doc, ["属性名", "含义", "现场调整方法"], [
        ("启用", "该相机是否参与项目", "CAM1/CAM2组要同步启用；不要只启用一台后宣称双相机有效"),
        ("工件位", "A或B工件槽位", "CAM1/2通常绑定A，CAM3/4通常绑定B"),
        ("视角角色", "主视角或补盲视角", "按相机实际安装和工艺可见区域选择"),
        ("设备地址/SDK端口", "海康设备网络连接，默认端口通常8000", "先用设备工具验证可达，再保存软件参数"),
        ("通道号", "直连相机通常为1", "多通道设备按现场通道表填写"),
        ("码流类型", "主码流/子码流等", "模型验证优先主码流；性能不足再评估子码流"),
        ("曝光时间(μs)", "单台相机曝光", "先保证运动目标不拖影，再平衡亮度；改动后重新确认ROI"),
        ("增益(dB)", "模拟增益", "优先补光/曝光，避免过高增益放大噪声"),
    ], [1.6, 2.5, 2.3])
    doc.add_heading("5.5.3 工件与拉铆枪", level=3)
    add_table(doc, ["属性名", "怎么配置", "注意"], [
        ("启用", "启用现场实际工件槽位", "A/B槽位是否启用要与相机组和PLC对应"),
        ("工件位编号/显示名称", "例如A/工件A、B/工件B", "名称用于日志和调试，不要与另一槽位混淆"),
        ("拉铆枪编号", "填写现场工装/枪的逻辑编号", "用于动作证据和追溯，必须与现场标识一致"),
        ("相机编号", "工件A绑定CAM1、CAM2；工件B绑定CAM3、CAM4", "双相机操作要求组内两路同时可用"),
        ("相机断线停止工件", "通常保持启用", "任一路断线时停止该工件周期，避免单边证据误判"),
    ], [1.8, 2.8, 1.8])

    doc.add_heading("6. 离线调试操作", level=1)
    doc.add_heading("6.1 双视频同步检测", level=2)
    add_numbered(doc, [
        "在主窗体选择“相机操作 → 离线视频检测 → CAM1+CAM2同步检测”，或选择“CAM3+CAM4同步检测”。",
        "在第一个文件对话框选择第一路视频，再在第二个文件对话框选择第二路视频；两段视频应来自同一工件/同一动作过程，起始时刻尽量一致。",
        "确认两个视频窗口均开始播放，观察叠加框、枪嘴十字点、关键点、孔位ROI和当前SOP步骤。",
        "当前版本两路视频使用相同时间轴直接启动，已取消原先固定1.5秒延时补偿；若样本本身不同步，应重新导出或重新采集样本。",
        "检测完成后查看日志中的两路播放完成、AIDT回执、步骤状态和最终结果；需要中止时选择“停止离线视频检测”。",
    ])
    add_callout(doc, "样本选择要求", "离线双视频不是把任意两段视频拼在一起。两路视频应对应同一工件、同一次动作、相同或可对齐的开始时刻；否则算法看到的动作差异可能来自样本不同步，而不是软件问题。")
    doc.add_heading("6.2 离线读图检测", level=2)
    add_numbered(doc, [
        "选择“相机操作 → 离线读图检测”，选择一张本地图片。",
        "使用它检查静态目标、关键点、参考点和ROI映射，适合排查模型、标定和图像质量。",
        "离线读图只验证单张图像通路，不等价于双相机视频同步检测，也不等价于PLC闭环。",
    ])
    doc.add_heading("6.3 离线调试判定表", level=2)
    add_table(doc, ["现象", "优先检查"], [
        ("无框/无关键点", "AIDT服务、模型版本、图像格式、曝光和目标是否在视野内"),
        ("有框但十字点偏移", "参考点、相机通道、标定/映射参数和ROI中心"),
        ("步骤不推进", "枪嘴/工具证据、步骤顺序、动作触发条件和视频起始同步"),
        ("一组视频能播，另一组打不开", "文件编码、路径权限、视频损坏和对应相机通道"),
        ("结果Invalid", "证据不足或不可测；先修采集/映射/可见性，不要直接改成NG"),
    ], [2.5, 3.9])

    doc.add_heading("7. 在线相机调试", level=1)
    doc.add_heading("7.1 连接与开始检测", level=2)
    add_numbered(doc, [
        "将运行模式设为在线，确认需要的相机已启用、IP和账号配置正确。",
        "重新启动软件或执行项目加载，观察日志中的相机登录结果；登录成功后暂不一定有视频流。",
        "点击“开始检测”，软件会按拓扑启动已配置相机预览和检测运行时。",
        "在没有PLC信号时，使用现场批准的手动测试入口或测试工件验证画面；不要在自动设备动作中随意点击测试按钮。",
        "确认CAM1+CAM2或CAM3+CAM4成对显示，检查两路曝光、焦距、视野和ROI。",
    ])
    doc.add_heading("7.2 同步抓拍当前画面", level=2)
    add_numbered(doc, [
        "选择“相机操作 → 抓拍当前画面 → 相机1+相机2 - 同步抓拍”，或选择相机3+相机4组。",
        "软件并行读取该组两路最新解码帧，并使用同一批次时间戳保存。",
        "默认目录为程序目录下的Media\\Snapshots\\yyyyMMdd；以日志显示的完整路径为准。",
        "检查两张图片是否来自同一组、同一时刻附近、画面清晰且ROI完整；任一路失败时软件会尝试回滚本次已成功文件。",
    ])
    doc.add_heading("7.3 同步录像", level=2)
    add_numbered(doc, [
        "选择“相机操作 → 开始录像 → 相机1+相机2 - 同步开始录像”，或选择相机3+相机4组。",
        "软件并行启动两路SDK录像，并使用同一批次时间戳；如果一条启动失败，会停止已启动的另一条，避免留下单边录像。",
        "动作完成后再次点击同一组菜单，执行同步停止录像；软件会等待文件封装并在日志中记录路径。",
        "默认目录为程序目录下的Media\\Recordings\\yyyyMMdd；检查两路MP4均存在且可播放。",
    ])
    add_callout(doc, "同步含义", "当前实现是软件级并行启动和统一命名批次，目标是避免人工逐路点击造成的明显时间差；它不能补偿两台相机内部曝光时钟、网络抖动或编码缓存差异。")

    doc.add_heading("8. PLC联调", level=1)
    doc.add_heading("8.1 联调前提", level=2)
    add_bullets(doc, [
        "运行模式为在线；需要联调的PLC Enabled=true，IP、端口、机架和槽号与PLC实际一致。",
        "相机组已登录并能在“开始检测”后稳定出流；AIDT服务和项目/ROI已通过离线验证。",
        "PLC程序已准备测试位，现场人员已确认不会触发危险机械动作。",
    ])
    doc.add_heading("8.2 开始/结束信号测试", level=2)
    add_numbered(doc, [
        "先让StartWork为非激活值，启动软件并观察PLC连接日志。",
        "将PLC1的开始信号切换到ActiveValue，验证CAM1+CAM2启动对应工件周期、清空旧SOP状态并开始周期录像/证据收集；PLC2同理对应CAM3+CAM4。",
        "动作完成后切换EndWork，验证当前周期收口、停止对应周期录像并生成周期结果。",
        "重复至少三次，记录开始时刻、结束时刻、相机组、日志和结果，确认没有串组或重复触发。",
    ])
    add_callout(doc, "边沿规则", "软件使用信号变化检测：刚连接时会先建立当前值基线，不会把已经保持为高的信号自动当作一次新开始。测试时应先回到非激活值，再切换到ActiveValue，形成清晰的下降/上升边沿。", "FFF4E5", "7A5A00")
    doc.add_heading("8.3 PLC异常定位", level=2)
    add_table(doc, ["日志/现象", "判断", "处理"], [
        ("连接超时/拒绝", "网络或PLC参数问题", "核对IP、端口102、防火墙、Rack/Slot和PLC运行状态"),
        ("已连接但开始不触发", "信号未产生边沿或地址不一致", "先拉低再拉高；核对DB500.22.0/对应配置"),
        ("PLC1触发CAM3/4", "拓扑或项目映射错误", "检查PLC1=工件A=CAM1/2，PLC2=工件B=CAM3/4"),
        ("结束后无结果", "周期未开始、证据不足或模型未返回", "回看开始日志、AIDT回执、ROI映射和EndWork时序"),
    ], [2.0, 2.1, 3.0])

    doc.add_heading("9. 算法与结果如何理解", level=1)
    doc.add_paragraph("在线或离线视频播放时，软件从解码帧中按约200ms间隔取样，保留每路最新帧并送入AIDT；AIDT返回目标框和关键点后，软件把参考点映射到当前视图，计算枪嘴/工具与孔位ROI的关系，再由SOP步骤状态机判断顺序，最后由双相机证据融合服务合并结果。")
    add_table(doc, ["结果", "含义", "现场动作"], [
        ("OK", "要求的SOP步骤均完成，证据满足规则", "允许进入下一工序，但仍按现场质量流程抽查"),
        ("NG", "有足够可见证据且动作/顺序不符合要求", "按不合格流程处理，保存媒体和日志"),
        ("Invalid", "没有足够有效证据，或当前不可测/不可注册", "先排查相机、遮挡、ROI、模型、时间轴和网络；不要直接当普通NG"),
    ], [1.0, 3.5, 1.9])
    add_callout(doc, "不要过度解读", "视觉系统证明的是当前配置下可见的工具位置、关键点、孔位关系和动作顺序；它不自动等价于拉铆枪机械力、铆钉强度或最终质量检验。质量结论应结合现场工艺和其他检测手段。", "FDECEC", "9B1C1C")

    doc.add_heading("10. 正常生产操作", level=1)
    add_numbered(doc, [
        "班前确认项目、运行模式、相机在线、PLC连接、磁盘空间和AIDT服务。",
        "点击“开始检测”，观察需要的双相机组均有稳定画面。",
        "让PLC按正常工艺产生开始信号；不要使用另一组菜单代替当前工件组。",
        "观察当前步骤、枪嘴十字点、ROI和日志；出现遮挡、丢帧或映射异常时按Invalid/故障流程停线确认。",
        "工件完成后等待结束信号和周期结果；必要时从Media目录导出对应录像/抓拍作为追溯证据。",
        "班后停止检测并按现场要求备份日志、结果和媒体，检查当天目录大小。",
    ])

    doc.add_heading("11. 常见故障处理", level=1)
    add_table(doc, ["故障", "现场检查顺序", "不要做的事"], [
        ("相机登录失败", "供电/网线 → IP → 账号 → SDK库 → 日志", "不要反复点击录像来代替连接测试"),
        ("相机已连接但无画面", "是否点击开始检测 → 预览状态 → PlayCtrl解码 → 最新帧", "不要把登录成功当作视频已采集"),
        ("同步抓拍不可用", "确认该组两路同时在线、已出流、磁盘可写", "不要单独抓一台后手工拼接成同步证据"),
        ("录像只有一边", "查看启动日志、停止封装日志和文件目录；软件会对部分启动失败回滚", "不要把两路文件改名后宣称帧级同步"),
        ("离线视频不同步", "确认两文件来自同一动作、起始时刻一致；当前无1.5秒补偿", "不要重新加固定延时掩盖样本问题"),
        ("AIDT无返回", "服务进程/地址 → 模型 → 图像格式 → request日志", "不要仅凭画面有图就判定模型正常"),
        ("结果Invalid", "可见性、遮挡、ROI映射、时间轴、帧率和网络", "不要未经证据把Invalid改成NG"),
    ], [1.5, 3.4, 1.5])

    doc.add_heading("12. 现场调试记录表", level=1)
    doc.add_paragraph("每次更改项目、模型、ROI、PLC地址或相机参数后，建议填写一份记录，便于区分软件版本问题、设备问题和样本问题。")
    add_table(doc, ["项目", "记录内容"], [
        ("日期/人员/项目", "日期、班次、调试人员、项目名、软件版本"),
        ("模式", "在线/离线；使用的相机组"),
        ("相机", "CAM1-4登录、预览、曝光、焦点、视野、同步抓拍和录像结果"),
        ("算法", "模型版本、ROI/参考点、离线双视频结果、OK/NG/Invalid样本"),
        ("PLC", "PLC1/PLC2连接、开始/结束边沿、车型读取、是否串组"),
        ("媒体与日志", "Snapshots/Recordings路径、关键日志、异常截图或视频文件名"),
        ("结论", "通过项、未通过项、责任人、下一步和复测时间"),
    ], [1.7, 4.7])

    doc.add_heading("13. 附录：调试完成判定", level=1)
    add_bullets(doc, [
        "离线CAM1+CAM2和CAM3+CAM4均能选择文件、同步启动、叠加算法结果并正常停止。",
        "在线需要使用的相机均能登录、预览和稳定解码；两组同步抓拍/录像均有成对文件。",
        "PLC1开始/结束只影响CAM1+CAM2，PLC2开始/结束只影响CAM3+CAM4；已验证信号边沿规则。",
        "模型、参考点、孔位ROI和SOP步骤在典型OK、NG、遮挡/不可判定样本上均有记录。",
        "现场人员理解OK、NG、Invalid差异，并知道日志与Media目录的追溯位置。",
        "所有未接入或未验证的枪状态、结果回写、视觉就绪接口已在交接记录中明确标注。",
    ])
    add_callout(doc, "交接建议", "交付现场时同时提供：本手册、项目配置备份、模型版本说明、PLC地址确认单、典型样本视频/图片、调试记录和异常处理联系人。")

    doc.save(OUT)
    print(OUT)


if __name__ == "__main__":
    build()
