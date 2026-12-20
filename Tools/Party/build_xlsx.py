"""연계판 데이터(data_chars.py, data_rest.py) → 엑셀 통합 문서."""
import math, openpyxl
from openpyxl.styles import Font, PatternFill, Alignment
from openpyxl.worksheet.datavalidation import DataValidation
from openpyxl.formatting.rule import CellIsRule
from data_chars import JAMIE, DYLAN, JESS, NOAH, MAX
from data_rest import *

OUT = '캐릭터_행동_테이블_연계판_v2.xlsx'

F = 'Arial'
HDR_FILL = PatternFill('solid', fgColor='20374D')
SEC_FILL = PatternFill('solid', fgColor='256569')
RED_FILL = PatternFill('solid', fgColor='904D32')
RED2_FILL = PatternFill('solid', fgColor='674239')
ID_FILL = PatternFill('solid', fgColor='DFEEEF')
ZEBRA = PatternFill('solid', fgColor='F3F7FA')
NOFILL = PatternFill(fill_type=None)
WRAP_C = Alignment(wrap_text=True, vertical='center')
WRAP_CC = Alignment(wrap_text=True, vertical='center', horizontal='center')

def est_h(vals, widths):
    lines = 1
    for v, w in zip(vals, widths):
        if v in (None, ''):
            continue
        n = 0
        for part in str(v).split('\n'):
            n += max(1, math.ceil(len(part) * 1.75 / max(w - 1, 4)))
        lines = max(lines, n)
    return max(27, 14 * lines + 10)

def header(ws, r, vals, fill=HDR_FILL, align=WRAP_CC, h=29):
    for c, v in enumerate(vals, 1):
        x = ws.cell(r, c, v)
        x.font = Font(name=F, size=10, bold=True, color='FFFFFF')
        x.fill = fill
        x.alignment = align
    ws.row_dimensions[r].height = h

def body(ws, r, vals, widths, zebra, id_fill=None, center_cols=()):
    fill = ZEBRA if zebra else NOFILL
    for c, v in enumerate(vals, 1):
        x = ws.cell(r, c, v if v != '' else None)
        if c == 1:
            x.font = Font(name=F, size=10, bold=True, color='19545E')
            x.fill = id_fill or fill
            x.alignment = WRAP_CC
        else:
            x.font = Font(name=F, size=10)
            x.fill = fill
            x.alignment = WRAP_CC if c in center_cols else WRAP_C
    ws.row_dimensions[r].height = est_h(vals, widths)

def set_widths(ws, widths):
    for i, w in enumerate(widths):
        ws.column_dimensions[openpyxl.utils.get_column_letter(i + 1)].width = w

import json, sys
from pathlib import Path
HERE = Path(__file__).resolve().parent
art_rows = json.loads((HERE / 'art_rows.json').read_text(encoding='utf-8'))
if len(sys.argv) > 1: OUT = sys.argv[1]

wb = openpyxl.Workbook()
wb.remove(wb.active)

# ---------- 드롭다운 옵션 (먼저 만들고 마지막으로 이동)
dd = wb.create_sheet('드롭다운 옵션')
opts = {'A': ['약속', '반응', '선호', '하위'], 'B': ['갈림길', '위험', '치명'],
        'C': ['대기', '작업 중', '완료'], 'D': ['P0', 'P1']}
kind_fill = {'약속': '9EC5F4', '반응': 'F4AE94', '선호': '91D68B', '하위': 'C2C2C2'}
for col, vals in opts.items():
    for i, v in enumerate(vals, 1):
        x = dd[f'{col}{i}']; x.value = v; x.font = Font(name=F, size=10)
        if v in kind_fill: x.fill = PatternFill('solid', fgColor=kind_fill[v])

# ---------- 공통 규칙
ws = wb.create_sheet('공통 규칙', 0)
W = [22, 78, 58]; set_widths(ws, W)
header(ws, 1, RULES_HEAD)
r = 2
for i, row in enumerate(RULES):
    body(ws, r, row, W, i % 2 == 0, ID_FILL); r += 1
for title, head, rows in [('게이지 — 반복 입력이 쌓이는 곳', GAUGE_HEAD, GAUGES), ('관문 — 딜런이 계단을 비우는 두 가지와 함정', GATE_HEAD, GATES)]:
    r += 1
    header(ws, r, (title, '', ''), SEC_FILL, Alignment(vertical='center', horizontal='left')); ws.merge_cells(start_row=r, start_column=1, end_row=r, end_column=3); r += 1
    header(ws, r, head, SEC_FILL); r += 1
    for i, row in enumerate(rows):
        body(ws, r, row, W, i % 2 == 0, ID_FILL); r += 1
ws.freeze_panes = 'A2'

# ---------- 고리
ws = wb.create_sheet('고리')
W = [7, 20, 30, 30, 30, 15, 17, 28]; set_widths(ws, W)
header(ws, 1, LINK_HEAD, h=32)
for i, row in enumerate(LINKS):
    body(ws, i + 2, row, W, i % 2 == 0, center_cols=(6,))
ws.freeze_panes = 'C2'

# ---------- 캐릭터
CH_HEAD = ('ID', '행동명', '부모행동', '구분', '선호도', '조건', '위치', '지속시간(분)', '연계', '대사')
CW = [8, 24, 10, 8, 9, 34, 17, 14, 46, 34]
for name, rows in [('제이미', JAMIE), ('딜런', DYLAN), ('제스', JESS), ('노아', NOAH), ('맥스', MAX)]:
    ws = wb.create_sheet(name)
    set_widths(ws, CW)
    header(ws, 1, CH_HEAD, h=40)
    rows = sorted(rows, key=lambda x: (x[0][0], int(x[0][1:])))
    for i, row in enumerate(rows):
        row = list(row)
        if row[4] == '': row[4] = None
        body(ws, i + 2, row, CW, i % 2 == 0, center_cols=(3, 4, 5, 8))
    last = 100
    dv = DataValidation(type='list', formula1="'드롭다운 옵션'!$A$1:$A$4", allow_blank=True)
    ws.add_data_validation(dv); dv.add(f'D2:D{last}')
    for k, col in kind_fill.items():
        ws.conditional_formatting.add(f'D2:D{last}', CellIsRule(operator='equal', formula=[f'"{k}"'], fill=PatternFill('solid', fgColor=col, bgColor=col)))
    ws.freeze_panes = 'C2'

# ---------- 오브젝트
ws = wb.create_sheet('오브젝트')
W = [7, 17, 16, 16, 22, 24, 17, 40, 15, 15, 48, 20, 16, 30]; set_widths(ws, W)
header(ws, 1, OBJ_HEAD + CARD_HEAD)
for i, row in enumerate(OBJECTS):
    body(ws, i + 2, row + CARDS.get(row[0], ("", "", "", "")), W, i % 2 == 0)
ws.freeze_panes = 'C2'

# ---------- 기로
ws = wb.create_sheet('기로')
W = [7, 22, 32, 42, 10, 30, 40]; set_widths(ws, W)
header(ws, 1, FORK_HEAD)
r = 2
sev_rows = []
for title, fill, rows in [('갈림길 — 실패가 아니라 다른 엔딩으로 가는 분기', SEC_FILL, FORKS_SPLIT),
                          ('관문 — 딜런에게 막히거나 기회를 놓침', RED_FILL, FORKS_GATE),
                          ('자정', RED2_FILL, FORKS_END)]:
    header(ws, r, (title,) + ('',) * 6, fill, Alignment(vertical='center', horizontal='left')); ws.merge_cells(start_row=r, start_column=1, end_row=r, end_column=7); r += 1
    for i, row in enumerate(rows):
        body(ws, r, row, W, i % 2 == 0, center_cols=(5,)); sev_rows.append(r); r += 1
dv = DataValidation(type='list', formula1="'드롭다운 옵션'!$B$1:$B$3", allow_blank=True)
ws.add_data_validation(dv)
for rr in sev_rows: dv.add(f'E{rr}')
ws.freeze_panes = 'C2'

# ---------- 엔딩
ws = wb.create_sheet('엔딩')
W = [9, 11, 30, 30, 26, 32, 32, 30]; set_widths(ws, W)
header(ws, 1, END_HEAD)
r = 2
for i, row in enumerate(ENDINGS):
    body(ws, r, row, W, i % 2 == 0, ID_FILL); r += 1
r += 1
header(ws, r, ('난이도', '쉬운 순서. 고리 수는 첫 입력에서 옷장이 열리기까지 거치는 인물 반응의 수.') + ('',) * 6, SEC_FILL, Alignment(vertical='center', horizontal='left'), 36)
ws.merge_cells(start_row=r, start_column=2, end_row=r, end_column=8); r += 1
header(ws, r, DIFF_HEAD, SEC_FILL); r += 1
for i, row in enumerate(DIFF):
    body(ws, r, row, W, i % 2 == 0, ID_FILL, center_cols=(2, 5, 7, 8)); r += 1
r += 1
header(ws, r, ('검산', '프로젝트의 C# 판정 코드를 Unity 없이 컴파일해 돌린 결과 (Tests/Party/Headless). 기본 대진과 초기 상태 기준.') + ('',) * 6, RED_FILL, Alignment(vertical='center', horizontal='left'), 36)
ws.merge_cells(start_row=r, start_column=2, end_row=r, end_column=8); r += 1
header(ws, r, CASE_HEAD[:7], RED2_FILL); r += 1
for i, row in enumerate(CASES):
    body(ws, r, row, W, i % 2 == 0, ID_FILL, center_cols=(2,)); r += 1
ws.freeze_panes = 'A2'

# ---------- 아트 (기존 목록 수정)
ART_EDIT = {
 'A12': (None, None, None, None, None, 'J13, J14, J54, M53, S63, N43, N01 외', None),
 'A23': (None, None, None, None, None, 'O10, S62, E1~E4', None),
 'A32': (None, None, '탁구대에서 냉장고 밑으로 굴러간다. 틈으로 일부가 보이다가 맥스가 손으로 끌어낸다.', None, None, 'O07, O17, M11', None),
 'A35': (None, None, '1층 소파 틈에서 진동한다. 딜런이 주머니에 넣고 나간다.', None, None, 'O08, D30', None),
 'A64': (None, None, None, None, None, 'O06, O07, M02, M11', None),
 'A67': (None, None, '“아무도 옷장을 열지 못했다.” 이번 밤에 관찰한 고리 수를 함께 보여 준다.', None, None, None, None),
 'A72': (None, None, None, None, None, 'O18, M40, N15', None),
 'A02': (None, '2층 딜런 방과 복도. 침대, 협탁, 책상, 계단, 복도 수납장', '옷장과 레코드는 별도 레이어. 복도 수납장에 담요와 딜런의 티를 둔다.', None, None, 'J53, M52, S62, N42, D50, D70', None),
 'A13': (None, '제이미 고유 포즈', '음료 만들기, 흘리기, 비틀거리기, 소파에 누워 자기(후드집업을 덮은 모습)', None, None, 'J12, J30, J71, J70', None),
 'A14': (None, '딜런 고유 포즈', '팔 벌려 막기, 휴대폰 집기, 물컵 건네기, 담요·티 들고 오기', None, None, 'D10, D21, D30, D51, D70, D71', None),
 'A15': (None, '제스 고유 포즈', '카메라 들기, 플래시, 춤 2~4프레임, 선풍기 켜기, ‘쉿’ 손짓', None, None, 'S11, S12, S13, S30, S32', None),
 'A16': (None, '맥스 고유 포즈', '냉장고 앞에 엎드려 공 꺼내기, 창가에서 부채질, 찬 캔 들기, 땀 흘리며 걷기', None, None, 'M11, M40~M43, M50', None),
 'A17': (None, '노아 고유 포즈', '떨기, 창문 닫기·선풍기 돌리기, 거절당해 어깨 으쓱, 후드 입기, 담요 두르기. 헤드폰 착용과 맨머리를 구분', None, None, 'N10~N25, N40, N41', None),
 'A18': (None, '의상 팔레트 스왑', '얼룩진 흰 티, 후드집업 착용(제이미·노아), 잠든 제이미 위 후드, 노아의 담요, 갈아입은 티(제이미·맥스)', None, None, 'J30, J31, J52, N10, N41, M51', None),
 'A20': (None, None, '회전 3프레임, 벽 쪽·소파 쪽. 소파를 향할 때만 바람 선. 유령은 조작할 수 없으므로 상호작용 반짝임 없음', None, None, 'O01, S12, N15', None),
 'A30': (None, '소파', '오른쪽은 후드집업 자리. 제이미가 누워도 노아가 앉을 옆 의자를 둔다.', None, None, 'O11, J70, N01, N13', None),
 'A40': (None, '인물 상태 아이콘', '게이지 칸: 취기 0~4, 열기 0~4, 추위 0~3. 얼룩, 더움(제스), 놀람, 차단', None, None, 'J13, M11, N19, J30, S12, D10', None),
 'A51': (None, '바람 선과 입김', '선풍기 바람 선과 창문 커튼을 따로 움직인다. 노아의 추위 2~3에는 입김, 맥스의 열기 3~4에는 땀방울', None, None, 'O01, O18, L09, M43', None),
 'A62': (None, '하단 안내와 상호작용 버튼', '공 ‘굴리기’, 스피커 ‘곡 넘기기’, 컵 ‘넘어뜨리기’ 등 유령이 만지는 물건에만 버튼. 창문·선풍기는 ‘살피기’만', None, None, 'O02, O07, O10, O20', None),
 'A63': (None, '기억 노트 패널 + 인물 초상 6개', '인물 게이지, 후드집업 주인, 일지, 관찰한 고리 목록(L01~L24), 힌트 3단계', None, None, '기억 시스템, 고리', None),
 'A69': (None, '냉장고', '공이 밑에 들어간 상태 표시. 맥스가 찬 캔을 꺼내는 문 열림 1프레임', None, None, 'O07, O17, M11, M43', None),
 'A70': (None, None, None, None, None, 'O18, M40, M41, N15', None),
 'A71': (None, '담요', '딜런이 들고 옴, 노아가 두름', None, None, 'O19, D70, D71, N41', None),
}
ART_DROP = {'A25'}
ART_EDIT.update({
 'A01': (None, None, '탁구대 오른쪽 옆에 빨간 컵과 헤드폰 자리. 소파 뒤 창문에는 폭설이 보인다. 정문과 공이 구를 길은 비워 둔다.', None, None, 'O07, O15, O17, O18, O20, O21', None),
 'A02': (None, '2층 딜런 방과 복도. 침대, 협탁, 책상, 계단, 복도 수납장', '옷장과 레코드는 별도 레이어. 복도 수납장에 담요와 딜런의 티를 둔다.', None, None, 'J53, M22, S62, N42, D50, D70', None),
 'A12': (None, None, None, None, None, 'J13, J14, J54, M23, S63, N43, N01 외', None),
 'A13': (None, '제이미 고유 포즈', '음료 만들기, 흘리기, 비틀거리기, 물 마시며 앉기, 소파에 누워 자기(후드집업을 덮은 모습)', None, None, 'J12, J30, J71, J72, J70', None),
 'A14': (None, '딜런 고유 포즈', '팔 벌려 막기, 휴대폰 집어 주머니에 넣기, 물컵 건네기, 담요·티 들고 오기', None, None, 'D10, D21, D30, D51, D70, D72', None),
 'A16': (None, '맥스 고유 포즈', '냉장고 앞에 엎드려 공 꺼내기, 창문 열기, 찬 캔 들기, 땀 흘리며 걷기', None, None, 'M11, M14, M40, M43, M20', None),
 'A17': (None, '노아 고유 포즈', '떨기, 창문 닫기·선풍기 돌리기, 후드 입기, 담요 두르기. 헤드폰 착용과 맨머리를 구분', None, None, 'N10~N25, N40, N41', None),
 'A18': (None, '의상 팔레트 스왑', '얼룩진 흰 티, 후드집업 착용(제이미·노아), 잠든 제이미 위 후드, 노아의 담요, 갈아입은 티(제이미·맥스)', None, None, 'J30, J41, J52, N10, N41, M21', None),
 'A35': (None, None, '1층 소파 틈에서 진동한다. 딜런이 주머니에 넣으면 사라진다.', None, None, 'O08, D30', None),
 'A40': (None, '인물 상태 아이콘', '머리 위 게이지 칸: 취기 0~4, 열기 0~4, 추위 0~3 (현재는 ■□ 글자로 구현). 얼룩, 놀람, 차단', None, None, 'J13, M14, N19, J30, D10', None),
 'A69': (None, '냉장고', '공이 밑에 들어간 상태 표시. 맥스가 찬 캔을 꺼내는 문 열림 1프레임', None, None, 'O07, O17, M11, M14, M43', None),
 'A70': (None, None, None, None, None, 'O18, M40, N15', None),
 'A71': (None, '담요', '딜런이 들고 옴, 노아가 두름. 수납장 안 모습 (현재 코드 도트)', None, None, 'O19, D70, D72, N41', None),
 'A72': (None, None, None, None, None, 'O18, M40, N15', None),
 'A73': (None, None, '음료가 찬 컵, 쏟아진 컵 (현재 코드 도트). 탁구대 오른쪽 옆, 예비 옷걸이가 있던 자리', None, None, 'O20, N21, N22', None),
 'A74': (None, None, '착용, 컵 옆에 내려놓음, 젖은 모습 (현재 코드 도트)', None, None, 'O21, N21~N25', None),
})
ART_ADD = [
 ['A44', '오브젝트', '딜런의 여벌 티', '수납장 안, 딜런이 들고 옴 (현재 코드 도트)', '약 18×12', 'P1', 'O22, D70, D72', '대기'],
 ['A42', '상태 아이콘', '고리 화살표', '인물 반응이 다음 인물로 이어질 때 두 이름표 사이에 1초 띄우는 작은 화살표', '12×12', 'P1', '고리 전체', '대기'],
 ['A43', 'UI', 'H 패널 게이지 막대', '취기·열기·추위 막대와 후드집업 주인 표시', '약 120×12', 'P0', 'H 패널', '대기'],
]
ws = wb.create_sheet('아트')
W = [9, 17, 34, 48, 16, 9, 27, 12]; set_widths(ws, W)
header(ws, 1, ('ID', '분류', '에셋', '상태·프레임', '크기', '우선', '쓰이는 곳', '진행'))
rows = []
for row in art_rows:
    if row[0] in ART_DROP: continue
    e = ART_EDIT.get(row[0])
    if e:
        row = [row[0]] + [n if n is not None else o for n, o in zip(e, row[1:])]
    rows.append(row)
rows += ART_ADD
rows.sort(key=lambda x: int(x[0][1:]))
for i, row in enumerate(rows):
    body(ws, i + 2, row, W, i % 2 == 0, center_cols=(5, 6, 8))
n = len(rows) + 1
dv1 = DataValidation(type='list', formula1="'드롭다운 옵션'!$D$1:$D$2"); dv2 = DataValidation(type='list', formula1="'드롭다운 옵션'!$C$1:$C$3")
ws.add_data_validation(dv1); ws.add_data_validation(dv2)
dv1.add(f'F2:F{n + 20}'); dv2.add(f'H2:H{n + 20}')
ws.freeze_panes = 'A2'

# ---------- 변경 내역
ws = wb.create_sheet('변경 내역')
W = [18, 40, 46, 40]; set_widths(ws, W)
header(ws, 1, CHANGES_HEAD)
for i, row in enumerate(CHANGES):
    body(ws, i + 2, row, W, i % 2 == 0, ID_FILL)
ws.freeze_panes = 'A2'

wb.move_sheet('드롭다운 옵션', offset=len(wb.sheetnames))
wb.save(OUT)
print(wb.sheetnames)
