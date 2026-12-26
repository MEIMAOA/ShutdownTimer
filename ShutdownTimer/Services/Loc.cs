using System;
using System.Collections.Generic;

namespace ShutdownTimer.Services
{
    /// <summary>多语言本地化（简体中文 / 繁體中文 / English / 日本語 / 한국어）。</summary>
    public static class Loc
    {
        public const string ZhCN = "zh-CN";
        public const string ZhTW = "zh-TW";
        public const string En = "en";
        public const string Ja = "ja";
        public const string Ko = "ko";

        public static readonly string[] Languages = { ZhCN, ZhTW, En, Ja, Ko };

        public static string Current { get; private set; } = ZhCN;

        public static event Action? LanguageChanged;

        private static readonly Dictionary<string, Dictionary<string, string>> Dict =
            new(StringComparer.Ordinal);

        public static bool IsValid(string? code) => code != null && Array.IndexOf(Languages, code) >= 0;

        public static void Set(string? code)
        {
            if (!IsValid(code)) code = ZhCN;
            if (Current == code) return;
            Current = code!;
            LanguageChanged?.Invoke();
        }

        public static string T(string zh)
        {
            if (Current == ZhCN) return zh;
            if (Dict.TryGetValue(zh, out var map) && map.TryGetValue(Current, out var t))
                return t;

            // 允许首尾空白不一致（XAML 里常用前导空格排版）
            string trimmed = zh.Trim();
            if (trimmed.Length > 0 && trimmed != zh &&
                Dict.TryGetValue(trimmed, out var map2) && map2.TryGetValue(Current, out var t2))
                return t2;

            return zh;
        }

        public static string LanguageName(string? code) => code switch
        {
            ZhTW => "繁體中文",
            En => "English",
            Ja => "日本語",
            Ko => "한국어",
            _ => "简体中文"
        };

        static Loc()
        {
            // ===== 品牌 / 开关 =====
            Add("时序", "時序", "ShutdownTimer", "シャットダウンタイマー", "셧다운 타이머");
            Add("导航", "導覽", "Navigation", "ナビゲーション", "탐색");
            Add("时间选择器", "時間選擇器", "Time picker", "時刻ピッカー", "시간 선택기");
            Add("关", "關", "Off", "オフ", "끔");
            Add("开", "開", "On", "オン", "켬");

            // ===== 导航 =====
            Add("主页", "主頁", "Home", "ホーム", "홈");
            Add("定时关机", "定時關機", "Scheduled Shutdown", "タイマーシャットダウン", "예약 종료");
            Add("启动项", "啟動項", "Startup Items", "スタートアップ項目", "시작 항목");
            Add("应用", "應用", "Apps", "アプリ", "앱");
            Add("系统状态", "系統狀態", "System Status", "システム状態", "시스템 상태");
            Add("清理优化", "清理優化", "Cleanup", "クリーンアップ", "정리 최적화");
            Add("网络连接", "網路連接", "Network", "ネットワーク", "네트워크");
            Add("系统监控", "系統監控", "Monitoring", "システム監視", "시스템 모니터링");
            Add("常用工具", "常用工具", "Tools", "ツール", "도구");
            Add("安全隐私", "安全隱私", "Security & Privacy", "セキュリティとプライバシー", "보안 및 개인 정보");
            Add("自动化", "自動化", "Automation", "自動化", "자동화");
            Add("外观体验", "外觀體驗", "Appearance", "外観", "모양");
            Add("检查更新", "檢查更新", "Check for Updates", "更新チェック", "업데이트 확인");
            Add("软件管控", "軟體管控", "App Control", "アプリ管理", "앱 관리");
            Add("教室工具", "教室工具", "Classroom Tools", "教室ツール", "교실 도구");
            Add("关于", "關於", "About", "情報", "정보");
            Add("设置", "設置", "Settings", "設定", "설정");

            // ===== 通用按钮 =====
            Add("刷新", "重新整理", "Refresh", "更新", "새로 고침");
            Add("删除", "刪除", "Delete", "削除", "삭제");
            Add("移除", "移除", "Remove", "削除", "제거");
            Add("添加", "新增", "Add", "追加", "추가");
            Add("添加时间", "新增時間", "Add Time", "時間を追加", "시간 추가");
            Add("卸载", "解除安裝", "Uninstall", "アンインストール", "제거");
            Add("清空", "清空", "Empty", "空にする", "비우기");
            Add("立即清理", "立即清理", "Clean Now", "今すぐクリーン", "지금 정리");
            Add("立即取消", "立即取消", "Cancel Now", "今すぐキャンセル", "지금 취소");
            Add("开始扫描", "開始掃描", "Start Scan", "スキャン開始", "스캔 시작");
            Add("开始诊断", "開始診斷", "Diagnose", "診断開始", "진단 시작");
            Add("结束进程", "結束處理程序", "End Process", "プロセス終了", "프로세스 종료");
            Add("打开位置", "開啟位置", "Open Location", "場所を開く", "위치 열기");
            Add("访问主页", "造訪首頁", "Visit Homepage", "ホームページへ", "홈페이지 방문");
            Add("查看全文", "檢視全文", "View Full Text", "全文を表示", "전체 보기");
            Add("编辑用户名", "編輯使用者名稱", "Edit Username", "ユーザー名を編集", "사용자 이름 편집");
            Add("更换头像", "更換頭像", "Change Avatar", "アバター変更", "아바타 변경");
            Add("选择", "選擇", "Choose", "選択", "선택");
            Add("默认", "預設", "Default", "既定", "기본");
            Add("重置", "重設", "Reset", "リセット", "초기화");
            Add("退出软件", "退出軟體", "Exit", "終了", "종료");
            Add("显示主窗口", "顯示主視窗", "Show Main Window", "メインウィンドウを表示", "메인 창 표시");
            Add("确定", "確定", "OK", "OK", "확인");
            Add("取消", "取消", "Cancel", "キャンセル", "취소");
            Add("关闭", "關閉", "Close", "閉じる", "닫기");
            Add("保存", "儲存", "Save", "保存", "저장");
            Add("下一步", "下一步", "Next", "次へ", "다음");
            Add("上一步", "上一步", "Back", "戻る", "이전");
            Add("完成", "完成", "Finish", "完了", "완료");
            Add("同意并继续", "同意並繼續", "Agree & Continue", "同意して続行", "동의하고 계속");
            Add("不同意", "不同意", "Disagree", "同意しない", "동의 안 함");
            Add("稍后", "稍後", "Later", "後で", "나중에");
            Add("前往更新", "前往更新", "Go to Update", "更新へ", "업데이트로 이동");
            Add("去登录", "去登入", "Sign In", "サインイン", "로그인");
            Add("卸载失败", "解除安裝失敗", "Uninstall failed", "アンインストール失敗", "제거 실패");
            Add("无法卸载", "無法解除安裝", "Cannot uninstall", "アンインストール不可", "제거할 수 없음");
            Add("卸载应用", "解除安裝應用", "Uninstall App", "アプリをアンインストール", "앱 제거");
            Add("刷新当前页面", "重新整理目前頁面", "Refresh current page", "現在のページを更新", "현재 페이지 새로 고침");
            Add("隐藏到托盘（需开启托盘）", "隱藏到系統匣（需開啟系統匣）", "Hide to tray (tray enabled)", "トレイに隠す（トレイ有効時）", "트레이로 숨기기(트레이 사용 시)");
            Add("切换到对应页面", "切換到對應頁面", "Switch to page", "ページへ切り替え", "해당 페이지로 전환");
            Add("打开网络设置", "開啟網路設定", "Open Network Settings", "ネットワーク設定を開く", "네트워크 설정 열기");
            Add("打开防火墙", "開啟防火牆", "Open Firewall", "ファイアウォールを開く", "방화벽 열기");
            Add("摄像头", "攝影機", "Camera", "カメラ", "카메라");
            Add("麦克风", "麥克風", "Microphone", "マイク", "마이크");
            Add("位置", "位置", "Location", "位置情報", "위치");
            Add("全部隐私设置", "全部隱私設定", "All Privacy Settings", "すべてのプライバシー設定", "모든 개인 정보 설정");

            // ===== 主页 =====
            Add("来自 GitHub 的最新资讯", "來自 GitHub 的最新資訊", "Latest News from GitHub", "GitHub からの最新情報", "GitHub 최신 소식");
            Add("正在加载…", "正在載入…", "Loading…", "読み込み中…", "로드 중…");
            Add("加载失败", "載入失敗", "Load failed", "読み込み失敗", "로드 실패");
            Add("接口限流", "介面限流", "API rate limit", "API 制限", "API 제한");
            Add("共", "共", "Total", "合計", "총");
            Add("个仓库", "個倉庫", "repos", "リポジトリ", "개 저장소");
            Add("总计", "總計", "stars", "スター", "별");
            Add("更新于", "更新於", "updated", "更新", "업데이트");
            Add("缓存于", "快取於", "cached", "キャッシュ", "캐시");
            Add("（缓存）", "（快取）", " (cached)", "（キャッシュ）", " (캐시)");
            Add("未能获取到资讯（网络不可用或请求超时）。点击「刷新」重试。",
                "未能取得資訊（網路不可用或請求逾時）。點擊「重新整理」重試。",
                "Could not fetch news (network unavailable or timeout). Click Refresh to retry.",
                "情報を取得できませんでした。「更新」で再試行してください。",
                "소식을 가져오지 못했습니다. 새로 고침을 눌러 다시 시도하세요.");
            Add("GitHub 接口触发限流（未登录每小时约 60 次），请稍后再试；点击「刷新」重新拉取。",
                "GitHub 介面觸發限流（未登入每小時約 60 次），請稍後再試；點擊「重新整理」重新拉取。",
                "GitHub API rate limit reached (~60/hour unauthenticated). Retry later or click Refresh.",
                "GitHub API の制限に達しました(未ログインで毎時約60回)。後でもう一度お試しください。",
                "GitHub API 제한에 도달했습니다(시간당 약 60회). 나중에 다시 시도하세요.");
            Add("当前为本地缓存数据（GitHub 接口可能被限流），可点击「刷新」尝试重新拉取。",
                "當前為本地快取資料（GitHub 介面可能被限流），可點擊「重新整理」嘗試重新拉取。",
                "Showing cached data (GitHub API may be rate-limited). Click Refresh to retry.",
                "ローカルキャッシュを表示しています。「更新」で再取得を試みてください。",
                "캐시된 데이터를 표시 중입니다. 새로 고침으로 다시 시도하세요.");

            // ===== 设置 =====
            Add("默认启动页", "預設啟動頁", "Default Startup Page", "既定の起動ページ", "기본 시작 페이지");
            Add("每次打开程序时默认进入的页面", "每次開啟程式時預設進入的頁面", "Page opened by default on launch", "起動時に既定で開くページ", "앱 시작 시 기본으로 열리는 페이지");
            Add("语言", "語言", "Language", "言語", "언어");
            Add("选择界面显示语言", "選擇介面顯示語言", "Choose display language", "表示言語を選択", "표시 언어 선택");
            Add("在系统托盘中显示", "在系統托盤中顯示", "Show in system tray", "システムトレイに表示", "시스템 트레이에 표시");
            Add("关闭窗口时继续在后台运行", "關閉視窗時繼續在背景執行", "Keep running in background when closed", "ウィンドウを閉じてもバックグラウンドで実行", "창을 닫아도 백그라운드에서 계속 실행");
            Add("调整用户信息、窗口外观与系统集成选项", "調整使用者資訊、視窗外觀與系統整合選項", "Adjust user info, appearance and system integration", "ユーザー情報・外観・システム連携を調整", "사용자 정보, 창 모양, 시스템 통합 옵션 조정");
            Add("用户名", "使用者名稱", "Username", "ユーザー名", "사용자 이름");
            Add("此项已被锁定，无法修改", "此項目已被鎖定，無法修改", "This item is locked and cannot be modified", "この項目はロックされており変更できません", "이 항목은 잠겨 있어 수정할 수 없습니다");
            Add("外观", "外觀", "Appearance", "外観", "모양");
            Add("窗口透明度", "視窗透明度", "Window Opacity", "ウィンドウ透過度", "창 투명도");
            Add("值越大越透明（需关闭背景图）", "值越大越透明（需關閉背景圖）", "Higher = more transparent (background off)", "大きいほど透明（背景画像オフ時）", "클수록 투명(배경 이미지 꺼짐)");
            Add("显示背景图片", "顯示背景圖片", "Show Background Image", "背景画像を表示", "배경 이미지 표시");
            Add("关闭后窗口呈透明效果", "關閉後視窗呈透明效果", "Window becomes transparent when off", "オフでウィンドウが透明に", "끄면 창이 투명해집니다");
            Add("背景图片", "背景圖片", "Background Image", "背景画像", "배경 이미지");
            Add("帮助", "說明", "Help", "ヘルプ", "도움말");
            Add("重看所有教程", "重看所有教學", "Replay All Tutorials", "すべてのチュートリアルを再表示", "모든 튜토리얼 다시 보기");
            Add("下次进入每个页面时重新显示使用教程", "下次進入每個頁面時重新顯示使用教學", "Show tutorials again on next visit", "次回各ページでチュートリアルを再表示", "다음 방문 시 튜토리얼 다시 표시");
            Add("系统集成", "系統整合", "System Integration", "システム連携", "시스템 통합");
            Add("危险选项", "危險選項", "Danger Zone", "危険な設定", "위험 옵션");
            Add("功能锁定", "功能鎖定", "Feature Lock", "機能ロック", "기능 잠금");
            Add("锁定定时关机", "鎖定定時關機", "Lock Scheduled Shutdown", "シャットダウンをロック", "예약 종료 잠금");
            Add("锁定托盘显示", "鎖定托盤顯示", "Lock Tray Icon", "トレイ表示をロック", "트레이 표시 잠금");
            Add("锁定用户名和头像", "鎖定使用者名稱和頭像", "Lock Username & Avatar", "ユーザー名とアバターをロック", "사용자 이름·아바타 잠금");
            Add("锁定窗口透明度", "鎖定視窗透明度", "Lock Window Opacity", "透過度をロック", "창 투명도 잠금");
            Add("锁定背景图", "鎖定背景圖", "Lock Background Image", "背景画像をロック", "배경 이미지 잠금");
            Add("锁定教程重置", "鎖定教學重設", "Lock Tutorial Reset", "チュートリアルリセットをロック", "튜토리얼 초기화 잠금");
            Add("锁定仅在本程序界面内有效，用户仍可通过手动编辑 config.json 修改设置。",
                "鎖定僅在本程式介面內有效，使用者仍可透過手動編輯 config.json 修改設定。",
                "Locks only apply within this app; users can still edit config.json manually.",
                "ロックはこのアプリ内でのみ有効です。config.json を手動編集すれば変更可能です。",
                "잠금은 이 앱 내에서만 유효하며 config.json을 수동 편집해 변경할 수 있습니다.");
            Add("请谨慎使用", "請謹慎使用", "Use with caution", "注意して使用してください", "주의해서 사용하세요");

            // ===== 定时关机页 =====
            Add("所有更改都会立即保存并生效", "所有變更都會立即儲存並生效", "All changes are saved and applied immediately", "変更はすぐに保存・適用されます", "모든 변경 사항은 즉시 저장·적용됩니다");
            Add("常规", "一般", "General", "一般", "일반");
            Add("启用时序", "啟用時序", "Enable Schedule", "スケジュールを有効化", "예약 활성화");
            Add("开启后将在每天指定时间自动关闭计算机", "開啟後將在每天指定時間自動關閉電腦", "Automatically shut down at scheduled times", "指定時刻に自動シャットダウン", "지정 시간에 자동으로 컴퓨터 종료");
            Add("关机时间", "關機時間", "Shutdown Time", "シャットダウン時刻", "종료 시간");
            Add("可添加多个时间段，并指定每天或某一天关机", "可新增多個時間段，並指定每天或某一天關機", "Add multiple times, daily or specific day", "毎日または特定曜日の時刻を追加", "여러 시간과 요일별 종료 추가");
            Add("开机自动启动", "開機自動啟動", "Start with Windows", "Windows 起動時に自動実行", "Windows 시작 시 자동 실행");
            Add("登录 Windows 后自动在后台静默运行", "登入 Windows 後自動在背景靜默執行", "Run silently in background after sign-in", "サインイン後にバックグラウンドで実行", "로그인 후 백그라운드에서 자동 실행");
            Add("操作", "操作", "Actions", "操作", "동작");
            Add("取消关机", "取消關機", "Cancel Shutdown", "シャットダウンをキャンセル", "종료 취소");
            Add("如果系统正在倒计时关机，可立即取消", "如果系統正在倒數關機，可立即取消", "Cancel the pending shutdown immediately", "保留中のシャットダウンをキャンセル", "진행 중인 종료를 즉시 취소");
            Add("每天", "每天", "Every day", "毎日", "매일");
            Add("周日", "週日", "Sun", "日", "일");
            Add("周一", "週一", "Mon", "月", "월");
            Add("周二", "週二", "Tue", "火", "화");
            Add("周三", "週三", "Wed", "水", "수");
            Add("周四", "週四", "Thu", "木", "목");
            Add("周五", "週五", "Fri", "金", "금");
            Add("周六", "週六", "Sat", "土", "토");

            // ===== 自动化 =====
            Add("让电脑按计划自动执行任务", "讓電腦按計畫自動執行任務", "Run tasks automatically on schedule", "スケジュールに沿って自動実行", "일정에 따라 자동으로 작업 실행");
            Add("定时重启", "定時重新啟動", "Scheduled Restart", "タイマー再起動", "예약 재시작");
            Add("每天自动重启", "每天自動重新啟動", "Auto restart every day", "毎日自動再起動", "매일 자동 재시작");
            Add("到达指定时间后自动重启电脑", "到達指定時間後自動重新啟動電腦", "Restart at the specified time", "指定時刻に再起動", "지정 시간에 자동 재시작");
            Add("定时休眠", "定時休眠", "Scheduled Hibernate", "タイマー休止", "예약 최대 절전");
            Add("每天自动休眠", "每天自動休眠", "Auto hibernate every day", "毎日自動休止", "매일 자동 최대 절전");
            Add("到达指定时间后自动进入休眠", "到達指定時間後自動進入休眠", "Hibernate at the specified time", "指定時刻に休止", "지정 시간에 자동 최대 절전");
            Add("定时锁定", "定時鎖定", "Auto Lock", "自動ロック", "자동 잠금");
            Add("无操作后自动锁定", "無操作後自動鎖定", "Auto lock after inactivity", "無操作で自動ロック", "미사용 시 자동 잠금");
            Add("设为 0 分钟则关闭此功能", "設為 0 分鐘則關閉此功能", "Set to 0 to disable", "0 分で無効", "0분으로 설정하면 기능 끔");
            Add("立即测试：锁定屏幕", "立即測試：鎖定螢幕", "Test Now: Lock Screen", "今すぐテスト：画面ロック", "지금 테스트: 화면 잠금");
            Add("立即测试：休眠", "立即測試：休眠", "Test Now: Hibernate", "今すぐテスト：休止", "지금 테스트: 최대 절전");
            Add("取消已计划的关机/重启", "取消已計畫的關機/重新啟動", "Cancel scheduled shutdown/restart", "予定のシャットダウン/再起動をキャンセル", "예약된 종료/재시작 취소");

            // ===== 应用 / 启动项 / 监控 =====
            Add("应用管理", "應用管理", "App Management", "アプリ管理", "앱 관리");
            Add("查看和卸载系统上已安装的应用", "檢視和解除安裝系統上已安裝的應用", "View and uninstall installed apps", "インストール済みアプリの表示と削除", "설치된 앱 보기 및 제거");
            Add("搜索应用名称…", "搜尋應用名稱…", "Search apps…", "アプリ名を検索…", "앱 검색…");
            Add("启动项管理", "啟動項管理", "Startup Management", "スタートアップ管理", "시작 항목 관리");
            Add("管理系统开机时自动运行的程序", "管理系統開機時自動執行的程式", "Manage programs that start with Windows", "起動時に実行するプログラムを管理", "Windows 시작 시 실행되는 프로그램 관리");
            Add("搜索进程…", "搜尋處理程序…", "Search processes…", "プロセスを検索…", "프로세스 검색…");
            Add("加载中…", "載入中…", "Loading…", "読み込み中…", "로드 중…");

            // ===== 清理优化 =====
            Add("释放磁盘空间，让电脑更流畅", "釋放磁碟空間，讓電腦更流暢", "Free up disk space for a smoother PC", "ディスクを解放して快適に", "디스크 공간 확보로 더 빠르게");
            Add("一键清理", "一鍵清理", "One-Click Cleanup", "ワンクリッククリーン", "원클릭 정리");
            Add("临时文件清理", "暫存檔清理", "Temporary File Cleanup", "一時ファイルの削除", "임시 파일 정리");
            Add("清空回收站", "清空資源回收筒", "Empty Recycle Bin", "ごみ箱を空にする", "휴지통 비우기");
            Add("删除回收站里的所有文件", "刪除資源回收筒裡的所有檔案", "Delete all files in the recycle bin", "ごみ箱内の全ファイルを削除", "휴지통의 모든 파일 삭제");
            Add("大文件扫描", "大檔案掃描", "Large File Scan", "大容量ファイルスキャン", "대용량 파일 스캔");
            Add("扫描目录", "掃描目錄", "Scan Directory", "スキャンディレクトリ", "스캔 디렉터리");
            Add("大于 100 MB", "大於 100 MB", "> 100 MB", "100 MB 以上", "100MB 초과");
            Add("大于 500 MB", "大於 500 MB", "> 500 MB", "500 MB 以上", "500MB 초과");
            Add("大于 1 GB", "大於 1 GB", "> 1 GB", "1 GB 以上", "1GB 초과");
            Add("大于 5 GB", "大於 5 GB", "> 5 GB", "5 GB 以上", "5GB 초과");
            Add("计算中…", "計算中…", "Calculating…", "計算中…", "계산 중…");
            Add("扫描中…", "掃描中…", "Scanning…", "スキャン中…", "스캔 중…");
            Add("清理临时文件", "清理暫存檔", "Clean Temporary Files", "一時ファイルを削除", "임시 파일 정리");
            Add("清理完成", "清理完成", "Cleanup Complete", "クリーンアップ完了", "정리 완료");
            Add("清理", "清理", "Clean", "クリーン", "정리");
            Add("将删除 %TEMP% 和 Windows\\Temp 中的临时文件，确定继续？",
                "將刪除 %TEMP% 和 Windows\\Temp 中的暫存檔，確定繼續？",
                "Delete temporary files in %TEMP% and Windows\\Temp. Continue?",
                "%TEMP% と Windows\\Temp の一時ファイルを削除します。続行しますか？",
                "%TEMP% 및 Windows\\Temp의 임시 파일을 삭제합니다. 계속할까요?");
            Add("确定要清空回收站吗？此操作不可撤销。",
                "確定要清空資源回收筒嗎？此操作無法復原。",
                "Empty the recycle bin? This cannot be undone.",
                "ごみ箱を空にしますか？この操作は元に戻せません。",
                "휴지통을 비울까요? 이 작업은 되돌릴 수 없습니다.");
            Add("删除了", "刪除了", "Deleted", "削除:", "삭제됨");
            Add("个文件，释放", "個檔案，釋放", "file(s), freed", "ファイル、解放", "개 파일, 확보");

            // ===== 网络 =====
            Add("检查网络状态、诊断连接问题", "檢查網路狀態、診斷連線問題", "Check network status and diagnose issues", "ネットワーク状態の確認と診断", "네트워크 상태 확인 및 문제 진단");
            Add("网络诊断", "網路診斷", "Network Diagnostics", "ネットワーク診断", "네트워크 진단");
            Add("网络适配器", "網路介面卡", "Network Adapters", "ネットワークアダプター", "네트워크 어댑터");

            // ===== 安全 =====
            Add("检查 Defender 状态，快速打开隐私设置", "檢查 Defender 狀態，快速開啟隱私設定", "Check Defender status and open privacy settings", "Defender の状態確認とプライバシー設定", "Defender 상태 확인 및 개인 정보 설정");
            Add("实时保护", "即時保護", "Real-time Protection", "リアルタイム保護", "실시간 보호");
            Add("病毒库更新时间", "病毒庫更新時間", "Virus Definitions Updated", "ウイルス定義更新日時", "바이러스 정의 업데이트");
            Add("隐私设置快捷入口", "隱私設定快捷入口", "Privacy Shortcuts", "プライバシー設定ショートカット", "개인 정보 설정 바로가기");

            // ===== 软件管控（教育版）=====
            Add("教育分支版专属：禁止打开或限制软件的使用时长与使用时间段",
                "教育分支版專屬：禁止開啟或限制軟體的使用時長與使用時間段",
                "Education only: block or limit app usage time and windows",
                "教育版限定：アプリの使用時間・時間帯を制限",
                "교육 전용: 앱 사용 시간 및 시간대 제한");
            Add("添加管控规则", "新增管控規則", "Add Control Rule", "ルールを追加", "제어 규칙 추가");
            Add("进程名或完整路径，如 game 或 C:\\path\\game.exe",
                "處理程序名稱或完整路徑，如 game 或 C:\\path\\game.exe",
                "Process name or full path, e.g. game",
                "プロセス名またはフルパス（例: game）",
                "프로세스 이름 또는 전체 경로(예: game)");
            Add("完全禁止", "完全禁止", "Fully Block", "完全にブロック", "완전 차단");
            Add("每日限时", "每日限時", "Daily Limit", "毎日の時間制限", "매일 시간 제한");
            Add("不限时长", "不限時長", "No Time Limit", "時間制限なし", "시간 제한 없음");
            Add("每日最多使用（分钟）：", "每日最多使用（分鐘）：", "Max minutes per day:", "1日の最大使用時間(分):", "하루 최대 사용(분):");
            Add("限制使用时间段", "限制使用時間段", "Restrict Time Window", "使用時間帯を制限", "사용 시간대 제한");
            Add("不限制", "不限制", "No restriction", "制限なし", "제한 없음");
            Add("仅允许在以下时间段使用", "僅允許在以下時間段使用", "Allow only during this window", "この時間帯のみ許可", "이 시간대에만 허용");
            Add("尚未添加任何规则", "尚未新增任何規則", "No rules added yet", "ルールはまだありません", "아직 규칙이 없습니다");

            // ===== 更新页 =====
            Add("从 GitHub Releases 获取最新版本", "從 GitHub Releases 取得最新版本", "Get the latest version from GitHub Releases", "GitHub Releases から最新版を取得", "GitHub Releases에서 최신 버전 가져오기");
            Add("版本信息", "版本資訊", "Version Info", "バージョン情報", "버전 정보");
            Add("当前版本", "目前版本", "Current Version", "現在のバージョン", "현재 버전");
            Add("更新渠道", "更新管道", "Update Channel", "更新チャネル", "업데이트 채널");
            Add("选择从哪个渠道接收更新", "選擇從哪個管道接收更新", "Choose which channel to update from", "更新元チャネルを選択", "업데이트를 받을 채널 선택");
            Add("正式版", "正式版", "Stable", "安定版", "정식 버전");
            Add("教育分支版", "教育分支版", "Education", "教育版", "교육 버전");
            Add("下载并安装更新", "下載並安裝更新", "Download & Install", "ダウンロードしてインストール", "다운로드 및 설치");
            Add("更新", "更新", "Update", "更新", "업데이트");
            Add("点击上方「检查更新」按钮开始检测。", "點擊上方「檢查更新」按鈕開始檢測。", "Click Check for Updates above to start.", "上の「更新チェック」をクリックして開始。", "위의 업데이트 확인 버튼을 눌러 시작하세요.");
            Add("关于自动更新", "關於自動更新", "About Auto Update", "自動更新について", "자동 업데이트 정보");
            Add("已是最新版本", "已是最新版本", "You're up to date", "最新バージョンです", "최신 버전입니다");
            Add("发现新版本", "發現新版本", "New Version Found", "新しいバージョン", "새 버전 발견");
            Add("将切换到", "將切換到", "Switch to", "切り替え:", "전환:");

            // ===== 关于页 =====
            Add("时序程序的相关信息", "時序程式的相關資訊", "About this program", "このプログラムについて", "이 프로그램 정보");
            Add("应用信息", "應用資訊", "App Info", "アプリ情報", "앱 정보");
            Add("应用名称", "應用名稱", "App Name", "アプリ名", "앱 이름");
            Add("版本", "版本", "Version", "バージョン", "버전");
            Add("版权信息", "版權資訊", "Copyright", "著作権", "저작권");
            Add("© 2026 MEIMAOA 版权所有", "© 2026 MEIMAOA 版權所有", "© 2026 MEIMAOA All rights reserved", "© 2026 MEIMAOA All rights reserved", "© 2026 MEIMAOA All rights reserved");
            Add("开源许可", "開源授權", "Open Source License", "オープンソースライセンス", "오픈 소스 라이선스");
            Add("本软件依据 Apache 2.0 许可证授权", "本軟體依據 Apache 2.0 授權條款授權", "Licensed under Apache 2.0", "Apache 2.0 ライセンス", "Apache 2.0 라이선스");
            Add("用户条款", "使用者條款", "Terms", "利用規約", "약관");
            Add("用户使用条款", "使用者使用條款", "Terms of Service", "利用規約", "이용 약관");
            Add("查看本软件的使用条款和免责声明", "檢視本軟體的使用條款和免責聲明", "View terms and disclaimers", "利用規約と免責事項を表示", "이용 약관 및 면책 조항 보기");
            Add("存储位置", "儲存位置", "Storage", "保存場所", "저장 위치");
            Add("配置文件", "設定檔", "Config File", "設定ファイル", "구성 파일");
            Add("退出", "退出", "Exit", "終了", "종료");
            Add("完全退出时序（关闭定时任务与软件管控）", "完全退出時序（關閉定時任務與軟體管控）", "Fully exit (stop schedules and app control)", "完全に終了（スケジュールとアプリ管理を停止）", "완전히 종료(예약 및 앱 관리 중지)");

            // ===== 条款 / 引导 =====
            Add("请在继续使用前仔细阅读以下条款", "請在繼續使用前仔細閱讀以下條款", "Please read the following terms carefully", "続行前に以下の規約をよくお読みください", "계속하기 전에 아래 약관을 읽어 주세요");
            Add("点击「同意」表示您接受本条款的全部内容", "點擊「同意」表示您接受本條款的全部內容", "Clicking Agree means you accept all terms", "「同意」をクリックすると全条項に同意したことになります", "동의를 누르면 모든 약관에 동의함을 의미합니다");
            Add("一个帮你管理电脑、让作息更规律的小助手。", "一個幫你管理電腦、讓作息更規律的小助手。", "A helper that manages your PC and keeps a regular routine.", "PC 管理と規則的な生活を助けるアシスタント。", "PC 관리와 규칙적인 생활을 돕는 도우미.");
            Add("接下来只需 4 步就能完成初始化配置。", "接下來只需 4 步就能完成初始化設定。", "Just 4 steps to complete setup.", "あと 4 ステップで初期設定が完了します。", "4단계만 거치면 초기 설정이 완료됩니다.");
            Add("每个步骤都有详细说明，点击「下一步」继续。", "每個步驟都有詳細說明，點擊「下一步」繼續。", "Each step has instructions; click Next.", "各ステップの説明を読み「次へ」で進みます。", "각 단계의 설명을 보고 다음을 눌러 진행하세요.");
            Add("选择配置方案", "選擇設定方案", "Choose a Setup Plan", "設定プランを選択", "설정 플랜 선택");
            Add("根据你的使用习惯选择，稍后随时可以修改。", "根據你的使用習慣選擇，稍後隨時可以修改。", "Choose based on your habits; change anytime.", "使用習慣に合わせて選択（後から変更可）。", "사용 습관에 따라 선택하세요(나중에 변경 가능).");
            Add("⭐ 推荐配置", "⭐ 推薦設定", "⭐ Recommended", "⭐ おすすめ", "⭐ 권장 설정");
            Add("⚙️ 自定义配置", "⚙️ 自訂設定", "⚙️ Custom", "⚙️ カスタム", "⚙️ 사용자 지정");
            Add("🍃 极简配置", "🍃 極簡設定", "🍃 Minimal", "🍃 最小限", "🍃 최소 설정");
            Add("个性化", "個人化", "Personalization", "パーソナライズ", "개인 설정");
            Add("让程序更符合你的风格。", "讓程式更符合你的風格。", "Make the app feel like yours.", "自分好みにカスタマイズ。", "앱을 내 스타일로.");
            Add("你的称呼（可选）", "你的稱呼（可選）", "Your Name (optional)", "名前（任意）", "이름(선택)");
            Add("输入你的名字", "輸入你的名字", "Enter your name", "名前を入力", "이름 입력");
            Add("界面主题", "介面主題", "Theme", "テーマ", "테마");
            Add("跟随系统", "跟隨系統", "System Default", "システムに従う", "시스템 기본");
            Add("浅色", "淺色", "Light", "ライト", "라이트");
            Add("深色", "深色", "Dark", "ダーク", "다크");
            Add("🎉 全部就绪！", "🎉 全部就緒！", "🎉 All Set!", "🎉 準備完了！", "🎉 모두 준비 완료!");
            Add("点击「完成」启动程序。", "點擊「完成」啟動程式。", "Click Finish to launch.", "「完了」をクリックして起動。", "완료를 눌러 시작하세요.");
            Add("点击空白处关闭", "點擊空白處關閉", "Click anywhere to close", "空白をクリックして閉じる", "빈 곳을 클릭하여 닫기");
            Add("欢迎 - 初始化配置", "歡迎 - 初始化設定", "Welcome - Setup", "ようこそ - 初期設定", "환영 - 초기 설정");

            // ===== 系统状态 / 工具 =====
            Add("系统设置", "系統設定", "System Settings", "システム設定", "시스템 설정");
            Add("管理工具", "管理工具", "Admin Tools", "管理ツール", "관리 도구");
            Add("常用程序", "常用程式", "Common Programs", "よく使うプログラム", "자주 쓰는 프로그램");

            // ===== 弹窗 / 提示 =====
            Add("建议登录微软账户", "建議登入微軟帳戶", "Sign in to a Microsoft account", "Microsoft アカウントへのサインイン推奨", "Microsoft 계정 로그인 권장");
            Add("登录后可跨设备同步设置、更方便找回密码，还能使用 OneDrive。", "登入後可跨裝置同步設定、更方便找回密碼，還能使用 OneDrive。", "Sync settings, recover passwords, and use OneDrive.", "設定の同期・パスワード回復・OneDrive が利用できます。", "설정 동기화, 비밀번호 복구, OneDrive 사용 가능.");
            Add("检测到你当前使用的是本地账户。\n\n登录微软账户可以：\n• 跨设备同步设置和文件\n• 更方便地找回密码\n• 使用 OneDrive 云存储\n\n是否现在去系统设置？",
                "偵測到你目前使用的是本機帳戶。\n\n登入微軟帳戶可以：\n• 跨裝置同步設定和檔案\n• 更方便地找回密碼\n• 使用 OneDrive 雲端儲存\n\n是否現在去系統設定？",
                "You're using a local account.\n\nSign in to a Microsoft account to:\n• Sync settings and files across devices\n• Recover your password more easily\n• Use OneDrive cloud storage\n\nOpen system settings now?",
                "現在はローカルアカウントを使用しています。\n\nMicrosoft アカウントでサインインすると：\n• 設定やファイルをデバイス間で同期\n• パスワードを簡単に回復\n• OneDrive クラウドストレージを使用\n\n今すぐシステム設定を開きますか？",
                "현재 로컬 계정을 사용 중입니다.\n\nMicrosoft 계정으로 로그인하면:\n• 기기 간 설정·파일 동기화\n• 비밀번호를 쉽게 복구\n• OneDrive 클라우드 저장소 사용\n\n지금 시스템 설정을 열까요?");
            Add("是否前往「检查更新」页面？", "是否前往「檢查更新」頁面？", "Go to the update page?", "更新ページへ移動しますか？", "업데이트 페이지로 이동할까요?");
            Add("更新内容：", "更新內容：", "What's new:", "更新内容:", "업데이트 내용:");
            Add("当前版本：", "目前版本：", "Current version:", "現在のバージョン:", "현재 버전:");
            Add("最新版本：", "最新版本：", "Latest version:", "最新バージョン:", "최신 버전:");
            Add("删除启动项", "刪除啟動項", "Delete Startup Item", "スタートアップ項目を削除", "시작 항목 삭제");
            Add("结束", "結束", "End", "終了", "종료");
            Add("无法结束进程", "無法結束處理程序", "Cannot End Process", "プロセスを終了できません", "프로세스를 종료할 수 없음");
            Add("请输入新的用户名（1-20 字）", "請輸入新的使用者名稱（1-20 字）", "Enter a new username (1-20 chars)", "新しいユーザー名を入力（1-20文字）", "새 사용자 이름 입력(1-20자)");
            Add("用户名不能为空", "使用者名稱不能為空", "Username cannot be empty", "ユーザー名を空にはできません", "사용자 이름은 비워둘 수 없습니다");
            Add("请重新输入用户名。", "請重新輸入使用者名稱。", "Please re-enter the username.", "ユーザー名を再入力してください。", "사용자 이름을 다시 입력하세요.");
            Add("重看教程", "重看教學", "Replay Tutorials", "チュートリアルを再表示", "튜토리얼 다시 보기");
            Add("重置后，下次进入每个页面时会重新显示使用教程。", "重設後，下次進入每個頁面時會重新顯示使用教學。", "After reset, tutorials will show again on next visit.", "リセット後、次回各ページでチュートリアルが再表示されます。", "초기화 후 다음 방문 시 튜토리얼이 다시 표시됩니다.");
            Add("定时关机程序已在运行中。\n\n是否打开已开启的程序窗口？",
                "定時關機程式已在執行中。\n\n是否開啟已開啟的程式視窗？",
                "The program is already running.\n\nOpen the existing window?",
                "プログラムは既に実行中です。\n\n既存のウィンドウを開きますか？",
                "프로그램이 이미 실행 중입니다.\n\n기존 창을 열까요?");

            // ===== 补充：工具 / 硬件 / 更新说明 / 锁定说明 / 引导 =====
            Add("• 更新包从 GitHub Releases 下载，格式为 zip",
                "• 更新包從 GitHub Releases 下載，格式為 zip",
                "• Update packages are downloaded from GitHub Releases as zip",
                "• 更新パッケージは GitHub Releases から zip 形式でダウンロード",
                "• 업데이트 패키지는 GitHub Releases에서 zip 형식으로 다운로드");
            Add("• 下载完成后程序会自动退出，重启后即为新版本",
                "• 下載完成後程式會自動結束，重新啟動即為新版本",
                "• After download the app exits automatically; restart to apply",
                "• ダウンロード後アプリは自動終了します。再起動で新バージョンになります",
                "• 다운로드 후 앱이 자동 종료됩니다. 재시작하면 새 버전이 적용됩니다");
            Add("• 更新期间请勿手动关闭程序，否则可能导致更新失败",
                "• 更新期間請勿手動關閉程式，否則可能導致更新失敗",
                "• Do not close the app during updates, or the update may fail",
                "• 更新中はアプリを閉じないでください（失敗の原因になります）",
                "• 업데이트 중에는 앱을 닫지 마세요(실패할 수 있습니다)");
            Add("• 如自动更新失败，可手动下载 zip 解压覆盖",
                "• 如自動更新失敗，可手動下載 zip 解壓縮覆蓋",
                "• If auto update fails, download the zip and overwrite manually",
                "• 自動更新に失敗した場合、zip を手動でダウンロードして上書きしてください",
                "• 자동 업데이트 실패 시 zip을 수동으로 내려받아 덮어쓰세요");
            Add("👋 欢迎使用时序", "👋 歡迎使用時序", "👋 Welcome to ShutdownTimer", "👋 シャットダウンタイマーへようこそ", "👋 셧다운 타이머에 오신 것을 환영합니다");
            Add("一键打开 Windows 里藏得比较深的工具",
                "一鍵開啟 Windows 裡藏得比較深的工具",
                "One-click access to Windows tools buried deep",
                "Windows の奥深くにあるツールをワンクリックで",
                "Windows의 숨은 도구를 원클릭으로");
            Add("不开启任何自动功能，只保留基础界面。",
                "不開啟任何自動功能，只保留基礎介面。",
                "No automatic features; keep only the basic interface.",
                "自動機能は有効にせず、基本インターフェースのみ。",
                "자동 기능 없이 기본 인터페이스만 유지.");
            Add("保持默认值，稍后由你自己在设置里调整各项功能。",
                "保持預設值，稍後由你自己在設定裡調整各項功能。",
                "Keep defaults; adjust features later in Settings.",
                "既定値のままにして、後で設定で調整します。",
                "기본값을 유지하고 나중에 설정에서 조정하세요.");
            Add("主题", "主題", "Theme", "テーマ", "테마");
            Add("快捷键", "快速鍵", "Shortcuts", "ショートカット", "단축키");
            Add("任务管理器", "工作管理員", "Task Manager", "タスクマネージャー", "작업 관리자");
            Add("你的称呼", "你的稱呼", "Your Name", "あなたの名前", "이름");
            Add("内存", "記憶體", "Memory", "メモリ", "메모리");
            Add("启动应用", "啟動應用", "Startup Apps", "スタートアップアプリ", "시작 앱");
            Add("命令提示符", "命令提示字元", "Command Prompt", "コマンドプロンプト", "명령 프롬프트");
            Add("处理器", "處理器", "Processor", "プロセッサ", "프로세서");
            Add("头像", "頭像", "Avatar", "アバター", "아바타");
            Add("存储", "儲存", "Storage", "ストレージ", "저장소");
            Add("开机时长", "開機時長", "Uptime", "稼働時間", "가동 시간");
            Add("必填，例如：小明", "必填，例如：小明", "Required, e.g. Alex", "必須（例：たろう）", "필수, 예: 철수");
            Add("控制面板", "控制台", "Control Panel", "コントロールパネル", "제어판");
            Add("操作系统", "作業系統", "OS", "OS", "OS");
            Add("教育分支版（含软件管控功能）", "教育分支版（含軟體管控功能）", "Education (with app control)", "教育版（アプリ管理機能付き）", "교육 버전(앱 관리 기능 포함)");
            Add("文件资源管理器", "檔案總管", "File Explorer", "エクスプローラー", "파일 탐색기");
            Add("时序用户", "時序使用者", "ShutdownTimer User", "シャットダウンタイマーユーザー", "셧다운 타이머 사용자");
            Add("显示", "顯示", "Display", "ディスプレイ", "디스플레이");
            Add("服务", "服務", "Services", "サービス", "서비스");
            Add("查看电脑硬件和系统的整体情况", "檢視電腦硬體和系統的整體情況", "View overall hardware and system info", "ハードウェアとシステムの全体像を表示", "하드웨어와 시스템 전반 정보 보기");
            Add("核心数", "核心數", "Cores", "コア数", "코어 수");
            Add("每个页面首次进入时都会显示使用教程，逐步教你操作。", "每個頁面首次進入時都會顯示使用教學，逐步教你操作。", "Each page shows a tutorial on first visit, step by step.", "各ページ初回表示時にチュートリアルが表示され、順を追って案内します。", "각 페이지 첫 방문 시 튜토리얼이 표시되어 단계별로 안내합니다.");
            Add("每晚 23:00 自动关机，开启开机自启、系统托盘。适合大多数用户。", "每晚 23:00 自動關機，開啟開機自啟、系統匣。適合大多數使用者。", "Auto shutdown at 23:00, enable startup and tray. Suitable for most users.", "毎晩 23:00 に自動シャットダウン。自動起動とトレイを有効にします。ほとんどのユーザーに最適。", "매일 밤 23:00 자동 종료, 자동 시작 및 트레이 사용. 대부분의 사용자에게 적합.");
            Add("每晚 23:00 自动关机，开启开机自启、系统托盘与背景图。适合大多数用户。", "每晚 23:00 自動關機，開啟開機自啟、系統匣與背景圖。適合大多數使用者。", "Auto shutdown at 23:00, enable startup, tray and background image. Suitable for most users.", "毎晩 23:00 に自動シャットダウン。自動起動・トレイ・背景画像を有効にします。ほとんどのユーザーに最適。", "매일 밤 23:00 자동 종료, 자동 시작·트레이·배경 이미지 사용. 대부분의 사용자에게 적합.");
            Add("注册表", "登錄檔", "Registry", "レジストリ", "레지스트리");
            Add("电源", "電源", "Power", "電源", "전원");
            Add("硬件", "硬體", "Hardware", "ハードウェア", "하드웨어");
            Add("磁盘", "磁碟", "Disk", "ディスク", "디스크");
            Add("磁盘管理", "磁碟管理", "Disk Management", "ディスクの管理", "디스크 관리");
            Add("程序和功能", "程式和功能", "Programs and Features", "プログラムと機能", "프로그램 및 기능");
            Add("系统", "系統", "System", "システム", "시스템");
            Add("系统信息", "系統資訊", "System Information", "システム情報", "시스템 정보");
            Add("网络", "網路", "Network", "ネットワーク", "네트워크");
            Add("计算器", "計算機", "Calculator", "電卓", "계산기");
            Add("记事本", "記事本", "Notepad", "メモ帳", "메모장");
            Add("设备管理器", "裝置管理員", "Device Manager", "デバイスマネージャー", "장치 관리자");
            Add("调整程序的界面主题", "調整程式的介面主題", "Adjust the app's theme", "アプリのテーマを調整", "앱 테마 조정");
            Add("选择图片", "選擇圖片", "Choose Image", "画像を選択", "이미지 선택");
            Add("默认应用", "預設應用", "Default Apps", "既定のアプリ", "기본 앱");
            Add("定时关机页的开关和时间选择将被禁用", "定時關機頁的開關和時間選擇將被停用", "Scheduled Shutdown toggles and time pickers will be disabled", "シャットダウンページのスイッチと時刻選択が無効になります", "예약 종료 페이지의 스위치와 시간 선택이 비활성화됩니다");
            Add("开启后，对应功能的设置将被锁定，用户无法在界面上修改。请谨慎使用。", "開啟後，對應功能的設定將被鎖定，使用者無法在介面上修改。請謹慎使用。", "When enabled, the corresponding settings are locked and cannot be changed in the UI. Use with caution.", "有効にすると該当機能の設定がロックされ、UI から変更できなくなります。注意して使用してください。", "활성화하면 해당 기능 설정이 잠겨 UI에서 변경할 수 없습니다. 주의해서 사용하세요.");
            Add("托盘开关将被禁用", "系統匣開關將被停用", "Tray toggle will be disabled", "トレイのスイッチが無効になります", "트레이 스위치가 비활성화됩니다");
            Add("用户卡片上的编辑按钮将被禁用", "使用者卡片上的編輯按鈕將被停用", "The edit button on the user card will be disabled", "ユーザーカードの編集ボタンが無効になります", "사용자 카드의 편집 버튼이 비활성화됩니다");
            Add("透明度滑块将被禁用", "透明度滑桿將被停用", "Opacity slider will be disabled", "透過度スライダーが無効になります", "투명도 슬라이더가 비활성화됩니다");
            Add("背景图开关和选择按钮将被禁用", "背景圖開關和選擇按鈕將被停用", "Background image toggle and choose button will be disabled", "背景画像のスイッチと選択ボタンが無効になります", "배경 이미지 스위치와 선택 버튼이 비활성화됩니다");
            Add("重置教程按钮将被禁用", "重設教學按鈕將被停用", "Reset tutorials button will be disabled", "チュートリアルリセットボタンが無効になります", "튜토리얼 초기화 버튼이 비활성화됩니다");
            Add("提示：锁定仅在本程序界面内有效，用户仍可通过手动编辑 config.json 修改设置。", "提示：鎖定僅在本程式介面內有效，使用者仍可透過手動編輯 config.json 修改設定。", "Note: locks only apply within this app; users can still edit config.json manually.", "注意：ロックはこのアプリ内でのみ有効です。config.json を手動編集すれば変更可能です。", "참고: 잠금은 이 앱 내에서만 유효하며 config.json을 수동 편집해 변경할 수 있습니다.");
            Add("配置已保存。你可以随时通过左侧导航切换功能页面。", "設定已儲存。你可以隨時透過左側導覽切換功能頁面。", "Configuration saved. Switch pages anytime via the left navigation.", "設定を保存しました。左のナビゲーションでいつでもページを切り替えられます。", "설정이 저장되었습니다. 왼쪽 탐색에서 언제든 페이지를 전환할 수 있습니다.");
            Add("查询中…", "查詢中…", "Querying…", "照会中…", "조회 중…");
            Add("已开启", "已開啟", "Enabled", "有効", "사용 중");
            Add("未开启", "未開啟", "Disabled", "無効", "사용 안 함");
            Add("最新版本", "最新版本", "Latest", "最新", "최신 버전");
            Add("未知大小", "未知大小", "Unknown size", "サイズ不明", "알 수 없는 크기");
            Add("目标版本：", "目標版本：", "Target version:", "対象バージョン:", "대상 버전:");
            Add("包大小：", "封裝大小：", "Package size:", "パッケージサイズ:", "패키지 크기:");
            Add("渠道", "管道", "channel", "チャネル", "채널");
            Add("更新完成", "更新完成", "Update Complete", "アップデート完了", "업데이트 완료");
            Add("天", "天", "d", "日", "일");
            Add("小时", "小時", "h", "時間", "시간");
            Add("分", "分", "min", "分", "분");
            Add("秒", "秒", "s", "秒", "초");
            Add("项", "項", "items", "件", "개");
            Add("个进程", "個處理程序", "processes", "プロセス", "개 프로세스");
            Add("当前占用", "目前占用", "In use", "使用中", "현재 사용");
            Add("开机时长：", "開機時長：", "Uptime:", "稼働時間:", "가동 시간:");
            Add("线程", "執行緒", "threads", "スレッド", "스레드");
            Add("当前用户", "目前使用者", "Current user", "現在のユーザー", "현재 사용자");
            Add("所有用户", "所有使用者", "All users", "すべてのユーザー", "모든 사용자");
            Add("启动文件夹", "啟動資料夾", "Startup folder", "スタートアップフォルダー", "시작 폴더");

            // ===== 定制版密码 =====
            Add("设置密码", "設定密碼", "Set Password", "パスワードを設定", "비밀번호 설정");
            Add("设置密码（至少 4 位）", "設定密碼（至少 4 位）", "Set password (min 4 chars)", "パスワードを設定（4文字以上）", "비밀번호 설정(4자 이상)");
            Add("再次输入密码", "再次輸入密碼", "Confirm password", "パスワードを再入力", "비밀번호 다시 입력");
            Add("请输入密码", "請輸入密碼", "Enter password", "パスワードを入力", "비밀번호 입력");
            Add("密码错误", "密碼錯誤", "Wrong password", "パスワードが違います", "비밀번호가 틀렸습니다");
            Add("密码至少 4 位", "密碼至少 4 位", "Password must be at least 4 chars", "パスワードは4文字以上", "비밀번호는 4자 이상");
            Add("两次输入的密码不一致", "兩次輸入的密碼不一致", "Passwords do not match", "パスワードが一致しません", "비밀번호가 일치하지 않습니다");
            Add("提示", "提示", "Notice", "お知らせ", "안내");

            // ===== 定制版渠道 / 激活密钥 =====
            Add("定制版", "定製版", "Custom", "カスタム版", "커스텀 버전");
            Add("定制版（需激活密钥）", "定製版（需啟用金鑰）", "Custom (requires activation key)", "カスタム版（アクティベーションキーが必要）", "커스텀 버전(활성화 키 필요)");
            Add("请输入激活密钥", "請輸入啟用金鑰", "Enter activation key", "アクティベーションキーを入力", "활성화 키 입력");
            Add("切换到定制版", "切換到定製版", "Switch to Custom", "カスタム版へ切り替え", "커스텀 버전으로 전환");
            Add("切换为定制版需要激活密钥：", "切換為定製版需要啟用金鑰：", "Switching to Custom requires an activation key:", "カスタム版への切り替えにはアクティベーションキーが必要です：", "커스텀 버전으로 전환하려면 활성화 키가 필요합니다:");
            Add("激活密钥错误", "啟用金鑰錯誤", "Wrong activation key", "アクティベーションキーが違います", "활성화 키가 틀렸습니다");
            Add("确认切换", "確認切換", "Confirm switch", "切り替えを確認", "전환 확인");
            Add("请输入确认文字以继续", "請輸入確認文字以繼續", "Type the confirmation text to continue", "確認テキストを入力して続行", "확인 텍스트를 입력하여 계속");
            Add("切换前需要确认，请输入：", "切換前需要確認，請輸入：", "Type the following to confirm: ", "確認のため次を入力してください：", "확인을 위해 다음을 입력하세요: ");
            Add("切换到其他版本", "切換到其他版本", "Switch to another version", "別バージョンへ切り替え", "다른 버전으로 전환");
            Add("输入的确认文字不正确", "輸入的確認文字不正確", "The confirmation text is incorrect", "確認テキストが正しくありません", "확인 텍스트가 올바르지 않습니다");

            // ===== 文件夹保护（内置 FolderGuard）=====
            Add("文件夹保护", "資料夾保護", "Folder Protection", "フォルダー保護", "폴더 보호");
            Add("FolderGuard 已内置到 {0}：密码遮罩、子文件夹分级保护、单独密码、EFS + ACL 增强保护与录屏检测。", "FolderGuard 已內建到 {0}：密碼遮罩、子資料夾階層式保護、個別密碼、EFS + ACL 增強保護與錄影偵測。", "FolderGuard is built into {0}: password overlay, tiered subfolder protection, per-folder passwords, EFS + ACL enhanced protection and screen-recording detection.", "FolderGuard は {0} に組み込まれました：パスワード画面、サブフォルダーの段階的保護、個別パスワード、EFS + ACL 強化保護、画面録画の検出。", "FolderGuard가 {0}에 내장되었습니다: 비밀번호 오버레이, 하위 폴더 단계별 보호, 폴더별 비밀번호, EFS + ACL 강화 보호, 화면 녹화 감지.");
            Add("FolderGuard 不再作为独立功能程序运行；设置会立即由 {0} 内置的保护引擎生效。", "FolderGuard 不再作為獨立功能程式執行；設定會立即由 {0} 內建的保護引擎生效。", "FolderGuard no longer runs as a separate program; settings take effect immediately in the protection engine built into {0}.", "FolderGuard は独立した機能プログラムとしては動作しません。設定は {0} に組み込まれた保護エンジンですぐに有効になります。", "FolderGuard는 더 이상 별도의 프로그램으로 실행되지 않습니다. 설정은 {0}에 내장된 보호 엔진에서 즉시 적용됩니다.");
            Add("• 全屏密码遮罩由 {0} 进程内的保护引擎提供；配置使用 AES-256-GCM 加密并保存多个冗余副本。", "• 全螢幕密碼遮罩由 {0} 處理程序內的保護引擎提供；設定使用 AES-256-GCM 加密並儲存多個備援副本。", "• The full-screen password overlay is provided by the protection engine inside the {0} process; configuration is encrypted with AES-256-GCM and saved with multiple redundant copies.", "• 全画面のパスワード画面は {0} プロセス内の保護エンジンが提供します。設定は AES-256-GCM で暗号化され、複数の冗長コピーとして保存されます。", "• 전체 화면 비밀번호 오버레이는 {0} 프로세스 내부의 보호 엔진이 제공합니다. 설정은 AES-256-GCM으로 암호화되어 여러 중복 사본으로 저장됩니다.");
            Add("• EFS + ACL 需 NTFS，并由 Windows 的 cipher / icacls 执行；请确保当前账户的 EFS 证书与密钥可用，丢失将无法恢复加密文件。", "• EFS + ACL 需要 NTFS，並由 Windows 的 cipher / icacls 執行；請確保目前帳戶的 EFS 憑證與金鑰可用，遺失將無法復原加密檔案。", "• EFS + ACL requires NTFS and is applied by Windows' cipher / icacls; make sure the EFS certificate and key of the current account are available — if lost, encrypted files cannot be recovered.", "• EFS + ACL には NTFS が必要で、Windows の cipher / icacls によって実行されます。現在のアカウントの EFS 証明書とキーが利用可能であることを確認してください。失われると暗号化されたファイルは復元できません。", "• EFS + ACL은 NTFS가 필요하며 Windows의 cipher / icacls로 실행됩니다. 현재 계정의 EFS 인증서와 키를 사용할 수 있는지 확인하세요. 잃어버리면 암호화된 파일을 복구할 수 없습니다.");
            Add("• 检测到 OBS、Bandicam、ShareX 等常见录屏软件时，保护范围会扩大到受保护文件夹的上一级目录，并显示顶部提示。", "• 偵測到 OBS、Bandicam、ShareX 等常見錄影軟體時，保護範圍會擴大到受保護資料夾的上一層目錄，並顯示頂部提示。", "• When common screen recorders such as OBS, Bandicam or ShareX are detected, protection expands to the parent folder of protected folders and a top banner is shown.", "• OBS、Bandicam、ShareX などの一般的な画面録画ソフトを検出すると、保護範囲が保護フォルダーの親ディレクトリまで広がり、上部に通知が表示されます。", "• OBS, Bandicam, ShareX 등 자주 쓰는 화면 녹화 앱이 감지되면 보호 범위가 보호 폴더의 상위 폴더까지 넓어지고 상단 알림이 표시됩니다.");
            Add("• 该功能是资源管理器界面层的访问限制，并非防管理员或内核级方案；第三方文件管理器、命令行等不在遮罩覆盖范围。", "• 此功能是檔案總管介面層的存取限制，並非防管理員或核心層級方案；第三方檔案總管、命令列等不在遮罩涵蓋範圍。", "• This is an Explorer UI-level access restriction, not an admin-proof or kernel-level solution; third-party file managers, command lines, etc. are not covered by the overlay.", "• この機能はエクスプローラーの UI 層でのアクセス制限であり、管理者対策やカーネルレベルの保護ではありません。サードパーティのファイルマネージャーやコマンドラインなどは対象外です。", "• 이 기능은 탐색기 UI 계층의 접근 제한이며 관리자 방지나 커널 수준의 보호가 아닙니다. 타사 파일 관리자, 명령줄 등은 차단 대상이 아닙니다.");
            Add("1. 设置并保存访问密码。", "1. 設定並儲存存取密碼。", "1. Set and save the access password.", "1. アクセスパスワードを設定して保存します。", "1. 접근 비밀번호를 설정하고 저장합니다.");
            Add("2. 在「受保护的文件夹」中选择一个目录；还可以添加已保护目录的子文件夹以获得分级保护。", "2. 在「受保護的資料夾」中選擇一個目錄；還可以新增已保護目錄的子資料夾以獲得階層式保護。", "2. Pick a directory in Protected folders; you can also add subfolders of a protected folder for tiered protection.", "2. 「保護されているフォルダー」でディレクトリを選択します。保護されたフォルダーのサブフォルダーを追加すると段階的な保護ができます。", "2. '보호된 폴더'에서 디렉터리를 선택합니다. 보호된 폴더의 하위 폴더를 추가하면 단계별 보호가 가능합니다.");
            Add("3. 需要时选中文件夹，为其启用 EFS + ACL 增强保护或设置单独密码。", "3. 需要時選取資料夾，為其啟用 EFS + ACL 增強保護或設定個別密碼。", "3. When needed, select a folder to enable EFS + ACL enhanced protection or set a separate password.", "3. 必要に応じてフォルダーを選択し、EFS + ACL 強化保護や個別パスワードを設定します。", "3. 필요하면 폴더를 선택하여 EFS + ACL 강화 보호를 켜거나 별도 비밀번호를 설정하세요.");
            Add("EFS + ACL 增强保护", "EFS + ACL 增強保護", "EFS + ACL enhanced protection", "EFS + ACL 強化保護", "EFS + ACL 강화 보호");
            Add("保存访问密码并继续", "儲存存取密碼並繼續", "Save access password and continue", "アクセスパスワードを保存して続行", "접근 비밀번호 저장 후 계속");
            Add("保护状态", "保護狀態", "Protection status", "保護の状態", "보호 상태");
            Add("单独访问密码", "個別存取密碼", "Folder-specific password", "個別アクセスパスワード", "개별 접근 비밀번호");
            Add("访问密码", "存取密碼", "Access password", "アクセスパスワード", "접근 비밀번호");
            Add("访问密码（4–128 个字符）", "存取密碼（4–128 個字元）", "Access password (4–128 characters)", "アクセスパスワード（4〜128 文字）", "접근 비밀번호(4~128자)");
            Add("访问验证", "存取驗證", "Access verification", "アクセス認証", "접근 확인");
            Add("接下来", "接下來", "Next steps", "次に行うこと", "다음 단계");
            Add("可以继续添加已保护文件夹的子文件夹，实现打开子目录时再次验证的分级保护；子文件夹可使用自己的单独密码。", "可以繼續新增已保護資料夾的子資料夾，實現開啟子目錄時再次驗證的階層式保護；子資料夾可使用自己的個別密碼。", "You can add subfolders of a protected folder for tiered protection that asks again when a subfolder is opened; a subfolder can have its own password.", "保護フォルダーのサブフォルダーを追加すると、サブディレクトリを開くときに再認証する段階的保護ができます。サブフォルダーには個別のパスワードも設定できます。", "보호된 폴더의 하위 폴더를 추가하면 하위 디렉터리를 열 때 다시 확인하는 단계별 보호가 적용됩니다. 하위 폴더에는 별도 비밀번호를 사용할 수 있습니다.");
            Add("立即重新锁定", "立即重新鎖定", "Lock again now", "今すぐ再ロック", "지금 다시 잠금");
            Add("密码错误，请重试。", "密碼錯誤，請重試。", "Wrong password. Try again.", "パスワードが違います。再試行してください。", "비밀번호가 틀렸습니다. 다시 시도하세요.");
            Add("密码使用 ML-KEM-768（后量子密钥封装）+ AES-256-GCM 保护后保存；配置文件之外不会保存明文密码。", "密碼使用 ML-KEM-768（後量子金鑰封裝）+ AES-256-GCM 保護後儲存；設定檔之外不會儲存明文密碼。", "The password is protected with ML-KEM-768 (post-quantum key encapsulation) + AES-256-GCM before saving; the plaintext password is never stored outside the configuration file.", "パスワードは ML-KEM-768（耐量子鍵カプセル化）+ AES-256-GCM で保護して保存されます。設定ファイル以外に平文パスワードは保存されません。", "비밀번호는 ML-KEM-768(양자 내성 키 캡슐화) + AES-256-GCM으로 보호되어 저장됩니다. 설정 파일 외에는 평문 비밀번호가 저장되지 않습니다.");
            Add("内置 FolderGuard 保护引擎", "內建 FolderGuard 保護引擎", "Built-in FolderGuard protection engine", "組み込み FolderGuard 保護エンジン", "내장 FolderGuard 보호 엔진");
            Add("启用后使用 Windows EFS 加密文件内容并收紧 ACL（仅 NTFS）；对当前文件夹的子文件夹也会应用。", "啟用後使用 Windows EFS 加密檔案內容並收緊 ACL（僅 NTFS）；對目前資料夾的子資料夾也會套用。", "When enabled, file contents are encrypted with Windows EFS and ACLs are tightened (NTFS only); also applies to subfolders of the current folder.", "有効にすると Windows EFS でファイルの内容を暗号化し、ACL を厳格化します（NTFS のみ）。現在のフォルダーのサブフォルダーにも適用されます。", "사용하면 Windows EFS로 파일 내용을 암호화하고 ACL을 강화합니다(NTFS 전용). 현재 폴더의 하위 폴더에도 적용됩니다.");
            Add("清除单独密码", "清除個別密碼", "Clear folder password", "個別パスワードを削除", "개별 비밀번호 지우기");
            Add("全局访问密码", "全域存取密碼", "Global access password", "グローバルアクセスパスワード", "전역 접근 비밀번호");
            Add("尚未添加受保护文件夹。点击「添加文件夹」选择要保护的目录。", "尚未新增受保護資料夾。點擊「新增資料夾」選擇要保護的目錄。", "No protected folders yet. Click “Add folder” to choose a directory to protect.", "保護フォルダーはまだありません。「フォルダーを追加」をクリックして保護するディレクトリを選んでください。", "아직 보호된 폴더가 없습니다. '폴더 추가'를 클릭하여 보호할 디렉터리를 선택하세요.");
            Add("设置单独密码", "設定個別密碼", "Set folder password", "個別パスワードを設定", "개별 비밀번호 설정");
            Add("设置单独密码后，该文件夹（及更具体的受保护子文件夹之前）使用单独密码验证，不再使用全局访问密码。", "設定個別密碼後，該資料夾（及更特定的受保護子資料夾之前）使用個別密碼驗證，不再使用全域存取密碼。", "After a folder password is set, this folder (until a more specific protected subfolder is reached) uses its own password instead of the global access password.", "個別パスワードを設定すると、このフォルダー（より具体的な保護サブフォルダーに至るまで）はグローバルアクセスパスワードではなく個別パスワードで認証します。", "개별 비밀번호를 설정하면 이 폴더(더 구체적인 보호 하위 폴더에 도달하기 전까지)는 전역 접근 비밀번호 대신 개별 비밀번호로 확인합니다.");
            Add("设置密码后即可添加受保护文件夹。打开受保护目录时会出现全屏密码遮罩；密码错误或取消会返回上一级。", "設定密碼後即可新增受保護資料夾。開啟受保護目錄時會出現全螢幕密碼遮罩；密碼錯誤或取消會返回上一層。", "Once a password is set you can add protected folders. Opening a protected directory shows a full-screen password overlay; a wrong password or cancel returns to the previous level.", "パスワードを設定すると保護フォルダーを追加できます。保護されたディレクトリを開くと全画面のパスワード画面が表示され、パスワードが違う場合やキャンセル時は前の階層に戻ります。", "비밀번호를 설정하면 보호된 폴더를 추가할 수 있습니다. 보호된 디렉터리를 열면 전체 화면 비밀번호 오버레이가 표시되며, 비밀번호가 틀리거나 취소하면 이전 단계로 돌아갑니다.");
            Add("设置文件夹访问密码", "設定資料夾存取密碼", "Set folder access password", "フォルダー アクセスパスワードを設定", "폴더 접근 비밀번호 설정");
            Add("受保护的文件夹", "受保護的資料夾", "Protected folders", "保護されているフォルダー", "보호된 폴더");
            Add("刷新状态", "重新整理狀態", "Refresh status", "状態を更新", "상태 새로 고침");
            Add("说明与安全边界", "說明與安全邊界", "Notes and security boundary", "説明とセキュリティ上の限界", "설명 및 보안 경계");
            Add("所选文件夹", "所選資料夾", "Selected folder", "選択したフォルダー", "선택한 폴더");
            Add("添加文件夹", "新增資料夾", "Add folder", "フォルダーを追加", "폴더 추가");
            Add("未启用", "未啟用", "Not enabled", "無効", "사용 안 함");
            Add("已启用", "已啟用", "Enabled", "有効", "사용");
            Add("文件夹保护服务未能启动", "資料夾保護服務未能啟動", "Folder protection service failed to start", "フォルダー保護サービスを開始できませんでした", "폴더 보호 서비스를 시작하지 못했습니다");
            Add("文件夹保护已设置访问密码。请输入访问密码后管理受保护文件夹、增强保护与单独密码。", "資料夾保護已設定存取密碼。請輸入存取密碼後管理受保護資料夾、增強保護與個別密碼。", "Folder protection has an access password. Enter it to manage protected folders, enhanced protection and folder passwords.", "フォルダー保護のアクセスパスワードが設定されています。入力すると、保護フォルダー・強化保護・個別パスワードを管理できます。", "폴더 보호에 접근 비밀번호가 설정되어 있습니다. 입력한 후 보호된 폴더, 강화 보호, 개별 비밀번호를 관리하세요.");
            Add("修改访问密码", "修改存取密碼", "Change access password", "アクセスパスワードを変更", "접근 비밀번호 변경");
            Add("验证并管理", "驗證並管理", "Verify and manage", "認証して管理", "확인 후 관리");
            Add("移除所选", "移除所選", "Remove selected", "選択項目を削除", "선택 항목 제거");
            Add("用于打开文件夹保护管理设置和退出文件夹访问；没有单独密码的受保护文件夹也使用它。修改前需验证当前密码。", "用於開啟資料夾保護管理設定和結束資料夾存取；沒有個別密碼的受保護資料夾也使用它。修改前需驗證目前的密碼。", "Used to open folder protection settings and leave folder access; protected folders without their own password use it too. The current password is verified before changing it.", "フォルダー保護の管理設定を開くときやフォルダーへのアクセスを終了するときに使います。個別パスワードのない保護フォルダーもこれを使います。変更前に現在のパスワードを確認します。", "폴더 보호 관리 설정을 열거나 폴더 접근을 끝낼 때 사용합니다. 개별 비밀번호가 없는 보호된 폴더도 이를 사용합니다. 변경 전에 현재 비밀번호를 확인합니다.");
            Add("再次输入访问密码", "再次輸入存取密碼", "Re-enter the access password", "アクセスパスワードを再入力", "접근 비밀번호 다시 입력");
            Add("保护服务未启动。请从 {0} 主程序启动（守护子进程不提供界面），或查看文件夹保护日志。", "保護服務未啟動。請從 {0} 主程式啟動（守護子處理程序不提供介面），或查看資料夾保護記錄。", "The protection service is not running. Start it from the {0} main program (guardian child processes have no UI), or check the folder protection log.", "保護サービスが開始されていません。{0} のメイン プログラムから起動してください（保護用の子プロセスには UI がありません）、またはフォルダー保護のログを確認してください。", "보호 서비스가 실행 중이 아닙니다. {0} 메인 프로그램에서 시작하세요(가디언 자식 프로세스에는 UI가 없음). 또는 폴더 보호 로그를 확인하세요.");
            Add("已保护 {0} 个文件夹", "已保護 {0} 個資料夾", "Protected folders: {0}", "保護済みフォルダー {0} 件", "보호된 폴더 {0}개");
            Add("已启用：文件内容由 EFS 加密，ACL 仅允许当前用户、SYSTEM 与管理员；原密码遮罩仍然保留。", "已啟用：檔案內容由 EFS 加密，ACL 僅允許目前使用者、SYSTEM 與管理員；原密碼遮罩仍然保留。", "Enabled: file contents are encrypted with EFS; the ACL allows only the current user, SYSTEM and administrators. The password overlay is still kept.", "有効：ファイルの内容は EFS で暗号化され、ACL は現在のユーザー、SYSTEM、管理者のみを許可します。パスワード画面は引き続き表示されます。", "사용: 파일 내용은 EFS로 암호화되고 ACL은 현재 사용자, SYSTEM, 관리자만 허용합니다. 비밀번호 오버레이는 그대로 유지됩니다.");
            Add("未启用：启用后使用 Windows EFS 加密文件内容并收紧 ACL（仅 NTFS），其他用户与 PE 无法读取。", "未啟用：啟用後使用 Windows EFS 加密檔案內容並收緊 ACL（僅 NTFS），其他使用者與 PE 無法讀取。", "Not enabled: enabling encrypts file contents with Windows EFS and tightens the ACL (NTFS only); other users and PE cannot read them.", "無効：有効にすると Windows EFS でファイルの内容を暗号化し ACL を厳格化します（NTFS のみ）。他のユーザーや PE からは読み取れません。", "사용 안 함: 사용하면 Windows EFS로 파일 내용을 암호화하고 ACL을 강화합니다(NTFS 전용). 다른 사용자와 PE는 읽을 수 없습니다.");
            Add("此文件夹已设置单独密码。打开它时需要输入单独密码，而不是全局访问密码；仍然使用最新的 PQC 加密存储。", "此資料夾已設定個別密碼。開啟它時需要輸入個別密碼，而不是全域存取密碼；仍然使用最新的 PQC 加密儲存。", "This folder has its own password. Opening it asks for the folder password instead of the global access password; it is still stored with the latest PQC encryption.", "このフォルダーには個別パスワードが設定されています。開くときはグローバルアクセスパスワードではなく個別パスワードを入力します。最新の PQC 暗号化で保存されます。", "이 폴더에는 개별 비밀번호가 설정되어 있습니다. 열 때 전역 접근 비밀번호 대신 개별 비밀번호를 입력합니다. 최신 PQC 암호화로 저장됩니다.");
            Add("此文件夹未设置单独密码，当前使用全局访问密码。", "此資料夾未設定個別密碼，目前使用全域存取密碼。", "This folder has no separate password; the global access password is used.", "このフォルダーには個別パスワードがなく、グローバルアクセスパスワードを使用します。", "이 폴더에는 별도 비밀번호가 없으며 전역 접근 비밀번호를 사용합니다.");
            Add("修改单独密码", "修改個別密碼", "Change folder password", "個別パスワードを変更", "개별 비밀번호 변경");
            Add("保护运行中", "保護執行中", "Protection active", "保護を実行中", "보호 실행 중");
            Add("等待添加受保护文件夹", "等待新增受保護資料夾", "Waiting for protected folders", "保護フォルダーの追加待ち", "보호된 폴더 추가 대기");
            Add("已保护 {0} 个文件夹，其中 {1} 个启用 EFS + ACL 增强保护。配置使用 AES-256-GCM 加密保存并带有冗余副本。", "已保護 {0} 個資料夾，其中 {1} 個啟用 EFS + ACL 增強保護。設定使用 AES-256-GCM 加密儲存並帶有備援副本。", "Protected folders: {0}, of which {1} use EFS + ACL enhanced protection. Configuration is saved with AES-256-GCM encryption and redundant copies.", "保護済みフォルダー {0} 件、うち {1} 件が EFS + ACL 強化保護を有効にしています。設定は AES-256-GCM で暗号化して保存され、冗長コピーがあります。", "보호된 폴더 {0}개 중 {1}개가 EFS + ACL 강화 보호를 사용합니다. 설정은 AES-256-GCM으로 암호화되어 중복 사본과 함께 저장됩니다.");
            Add("访问密码已设置，但目前没有受保护文件夹，因此尚不会拦截资源管理器访问。请添加至少一个文件夹。", "存取密碼已設定，但目前沒有受保護資料夾，因此尚不會攔截檔案總管存取。請新增至少一個資料夾。", "The access password is set, but there are no protected folders yet, so Explorer access is not intercepted. Add at least one folder.", "アクセスパスワードは設定されていますが、保護フォルダーがまだないためエクスプローラーのアクセスは止められません。少なくとも 1 つのフォルダーを追加してください。", "접근 비밀번호는 설정되었지만 보호된 폴더가 없어 탐색기 접근을 막지 않습니다. 폴더를 하나 이상 추가하세요.");
            Add("录屏保护：检测到 {0}。保护范围已扩大到受保护文件夹的上级目录。", "錄影保護：偵測到 {0}。保護範圍已擴大到受保護資料夾的上層目錄。", "Recording protection: {0} detected. Protection has expanded to the parent folder of protected folders.", "録画保護：{0} を検出しました。保護範囲が保護フォルダーの親ディレクトリまで広がりました。", "녹화 보호: {0} 감지됨. 보호 범위가 보호 폴더의 상위 폴더까지 넓어졌습니다.");
            Add("录屏保护：未检测到 OBS、Bandicam、ShareX 等常见录屏软件。", "錄影保護：未偵測到 OBS、Bandicam、ShareX 等常見錄影軟體。", "Recording protection: no common screen recorder (OBS, Bandicam, ShareX, etc.) detected.", "録画保護：OBS、Bandicam、ShareX などの一般的な画面録画ソフトは検出されませんでした。", "녹화 보호: OBS, Bandicam, ShareX 등 자주 쓰는 화면 녹화 앱이 감지되지 않았습니다.");
            Add("配置文件：{0}\n保护日志：{1}", "設定檔：{0}\n保護記錄：{1}", "Config file: {0}\nProtection log: {1}", "設定ファイル：{0}\n保護ログ：{1}", "설정 파일: {0}\n보호 로그: {1}");
            Add("两次输入的密码不一致。", "兩次輸入的密碼不一致。", "The two passwords do not match.", "2 回入力したパスワードが一致しません。", "두 번 입력한 비밀번호가 일치하지 않습니다.");
            Add("访问密码已设置。现在请添加至少一个受保护的文件夹。", "存取密碼已設定。現在請新增至少一個受保護的資料夾。", "The access password has been set. Now add at least one protected folder.", "アクセスパスワードを設定しました。次に保護するフォルダーを少なくとも 1 つ追加してください。", "접근 비밀번호가 설정되었습니다. 이제 보호할 폴더를 하나 이상 추가하세요.");
            Add("保存访问密码失败：", "儲存存取密碼失敗：", "Failed to save the access password: ", "アクセスパスワードの保存に失敗しました：", "접근 비밀번호 저장 실패: ");
            Add("请输入访问密码。", "請輸入存取密碼。", "Enter the access password.", "アクセスパスワードを入力してください。", "접근 비밀번호를 입력하세요.");
            Add("已清除所有资源管理器窗口的临时解锁状态。再次打开受保护文件夹时需要重新输入密码。", "已清除所有檔案總管視窗的暫時解鎖狀態。再次開啟受保護資料夾時需要重新輸入密碼。", "Temporary unlock state has been cleared in all Explorer windows. Opening protected folders again requires the password.", "すべてのエクスプローラー ウィンドウの一時的なロック解除をクリアしました。保護フォルダーを再び開くときはパスワードが必要です。", "모든 탐색기 창의 임시 잠금 해제 상태를 지웠습니다. 보호된 폴더를 다시 열면 비밀번호를 입력해야 합니다.");
            Add("无法添加", "無法新增", "Cannot add", "追加できません", "추가할 수 없습니다");
            Add("无法识别所选文件夹路径。", "無法辨識所選資料夾路徑。", "Cannot recognize the selected folder path.", "選択したフォルダーのパスを認識できません。", "선택한 폴더 경로를 인식할 수 없습니다.");
            Add("不能保护整个磁盘，请选择具体文件夹。", "不能保護整個磁碟，請選擇具體資料夾。", "The whole disk cannot be protected; choose a specific folder.", "ディスク全体は保護できません。具体的なフォルダーを選んでください。", "디스크 전체는 보호할 수 없습니다. 구체적인 폴더를 선택하세요.");
            Add("已经在保护列表中", "已在保護清單中", "Already in the protected list", "すでに保護リストにあります", "이미 보호 목록에 있습니다");
            Add("该文件夹已经在受保护文件夹中。", "該資料夾已經在受保護資料夾中。", "This folder is already in the protected folders.", "このフォルダーはすでに保護フォルダーに含まれています。", "이 폴더는 이미 보호된 폴더에 있습니다.");
            Add("无法将该文件夹加入保护列表。", "無法將該資料夾加入保護清單。", "Cannot add this folder to the protected list.", "このフォルダーを保護リストに追加できません。", "이 폴더를 보호 목록에 추가할 수 없습니다.");
            Add("保存失败", "儲存失敗", "Save failed", "保存に失敗しました", "저장 실패");
            Add("已添加受保护文件夹：{0}。设置已立即生效。", "已新增受保護資料夾：{0}。設定已立即生效。", "Protected folder added: {0}. The setting takes effect immediately.", "保護フォルダーを追加しました：{0}。設定はすぐに有効になります。", "보호된 폴더 추가됨: {0}. 설정이 즉시 적용됩니다.");
            Add("选择文件夹失败", "選擇資料夾失敗", "Failed to select folder", "フォルダーの選択に失敗しました", "폴더 선택 실패");
            Add("错误代码 0x{0:X8}", "錯誤代碼 0x{0:X8}", "Error code 0x{0:X8}", "エラー コード 0x{0:X8}", "오류 코드 0x{0:X8}");
            Add("移除受保护的文件夹？", "移除受保護的資料夾？", "Remove the protected folder?", "保護フォルダーを削除しますか？", "보호된 폴더를 제거할까요?");
            Add("将从保护列表中移除并先解除增强保护：\n\n{0}\n\n解除增强保护会解密该文件夹并恢复默认 ACL，之后文件不再受 EFS 保护。\n\n继续？", "將從保護清單中移除並先解除增強保護：\n\n{0}\n\n解除增強保護會解密該資料夾並還原預設 ACL，之後檔案不再受 EFS 保護。\n\n繼續？", "It will be removed from the protected list, after disabling enhanced protection:\n\n{0}\n\nDisabling enhanced protection decrypts the folder and restores the default ACL; files are no longer EFS-protected.\n\nContinue?", "保護リストから削除し、先に強化保護を解除します：\n\n{0}\n\n強化保護を解除するとフォルダーが復号され、既定の ACL に戻ります。以後ファイルは EFS で保護されません。\n\n続行しますか？", "보호 목록에서 제거하고 먼저 강화 보호를 해제합니다:\n\n{0}\n\n강화 보호를 해제하면 폴더가 복호화되고 기본 ACL로 복원되며, 이후 파일은 EFS로 보호되지 않습니다.\n\n계속할까요?");
            Add("将从保护列表中移除：\n\n{0}\n\n该文件夹不再显示密码遮罩。继续？", "將從保護清單中移除：\n\n{0}\n\n該資料夾不再顯示密碼遮罩。繼續？", "It will be removed from the protected list:\n\n{0}\n\nThe folder will no longer show the password overlay. Continue?", "保護リストから削除します：\n\n{0}\n\nこのフォルダーではパスワード画面が表示されなくなります。続行しますか？", "보호 목록에서 제거합니다:\n\n{0}\n\n이 폴더는 더 이상 비밀번호 오버레이를 표시하지 않습니다. 계속할까요?");
            Add("解除并移除", "解除並移除", "Disable and remove", "解除して削除", "해제 후 제거");
            Add("正在解除增强保护（解密并恢复 ACL）…", "正在解除增強保護（解密並還原 ACL）…", "Disabling enhanced protection (decrypting and restoring ACL)…", "強化保護を解除中（復号して ACL を復元）…", "강화 보호 해제 중(복호화 및 ACL 복원)…");
            Add("操作失败", "操作失敗", "Operation failed", "操作に失敗しました", "작업 실패");
            Add("解除增强保护失败，已取消移除。\n\n", "解除增強保護失敗，已取消移除。\n\n", "Failed to disable enhanced protection; removal cancelled.\n\n", "強化保護の解除に失敗したため、削除を中止しました。\n\n", "강화 보호 해제에 실패하여 제거를 취소했습니다.\n\n");
            Add("解除增强保护失败，已取消移除：", "解除增強保護失敗，已取消移除：", "Failed to disable enhanced protection; removal cancelled: ", "強化保護の解除に失敗したため削除を中止しました：", "강화 보호 해제에 실패하여 제거를 취소했습니다: ");
            Add("已移除受保护文件夹：", "已移除受保護資料夾：", "Protected folder removed: ", "保護フォルダーを削除しました：", "보호된 폴더 제거됨: ");
            Add("启用增强保护？", "啟用增強保護？", "Enable enhanced protection?", "強化保護を有効にしますか？", "강화 보호를 사용할까요?");
            Add("解除增强保护？", "解除增強保護？", "Disable enhanced protection?", "強化保護を解除しますか？", "강화 보호를 해제할까요?");
            Add("将对以下文件夹启用 EFS 加密并收紧 ACL：\n\n{0}\n\n• 其他 Windows 用户与 PE 无法读取文件内容；\n• 当前用户仍可在资源管理器访问（需要 FolderGuard 访问密码）；\n• 请确保当前账户的 EFS 证书/密钥可用，丢失将无法恢复文件。\n\n继续？", "將對以下資料夾啟用 EFS 加密並收緊 ACL：\n\n{0}\n\n• 其他 Windows 使用者與 PE 無法讀取檔案內容；\n• 目前使用者仍可在檔案總管存取（需要 FolderGuard 存取密碼）；\n• 請確保目前帳戶的 EFS 憑證/金鑰可用，遺失將無法復原檔案。\n\n繼續？", "EFS encryption will be enabled and the ACL tightened for:\n\n{0}\n\n• Other Windows users and PE cannot read the file contents;\n• The current user can still access it in Explorer (FolderGuard access password required);\n• Make sure the EFS certificate/key of the current account is available — if lost, files cannot be recovered.\n\nContinue?", "次のフォルダーで EFS 暗号化を有効にし、ACL を厳格化します：\n\n{0}\n\n• 他の Windows ユーザーと PE はファイルの内容を読めません；\n• 現在のユーザーはエクスプローラーからアクセスできます（FolderGuard のアクセスパスワードが必要）；\n• 現在のアカウントの EFS 証明書/キーが利用可能であることを確認してください。失われるとファイルは復元できません。\n\n続行しますか？", "다음 폴더에 EFS 암호화를 사용하고 ACL을 강화합니다:\n\n{0}\n\n• 다른 Windows 사용자와 PE는 파일 내용을 읽을 수 없습니다;\n• 현재 사용자는 탐색기에서 액세스할 수 있습니다(FolderGuard 접근 비밀번호 필요);\n• 현재 계정의 EFS 인증서/키를 사용할 수 있는지 확인하세요. 잃어버리면 파일을 복구할 수 없습니다.\n\n계속할까요?");
            Add("将解密该文件夹并恢复默认 ACL：\n\n{0}\n\n文件内容将不再由 EFS 加密保护，仅保留密码遮罩。继续？", "將解密該資料夾並還原預設 ACL：\n\n{0}\n\n檔案內容將不再由 EFS 加密保護，僅保留密碼遮罩。繼續？", "The folder will be decrypted and the default ACL restored:\n\n{0}\n\nFile contents will no longer be EFS-encrypted — only the password overlay remains. Continue?", "このフォルダーを復号し、既定の ACL に戻します：\n\n{0}\n\nファイルの内容は EFS で暗号化されなくなり、パスワード画面のみが残ります。続行しますか？", "이 폴더를 복호화하고 기본 ACL로 복원합니다:\n\n{0}\n\n파일 내용은 더 이상 EFS로 암호화되지 않으며 비밀번호 오버레이만 유지됩니다. 계속할까요?");
            Add("启用", "啟用", "Enable", "有効にする", "사용");
            Add("解除", "解除", "Disable", "解除", "해제");
            Add("正在启用增强保护（EFS 加密 + ACL）…", "正在啟用增強保護（EFS 加密 + ACL）…", "Enabling enhanced protection (EFS encryption + ACL)…", "強化保護を有効にしています（EFS 暗号化 + ACL）…", "강화 보호 사용 중(EFS 암호화 + ACL)…");
            Add("正在解除增强保护…", "正在解除增強保護…", "Disabling enhanced protection…", "強化保護を解除しています…", "강화 보호 해제 중…");
            Add("增强保护操作失败：", "增強保護操作失敗：", "Enhanced protection operation failed: ", "強化保護の操作に失敗しました：", "강화 보호 작업 실패: ");
            Add("已启用增强保护（EFS + ACL）。", "已啟用增強保護（EFS + ACL）。", "Enhanced protection enabled (EFS + ACL).", "強化保護を有効にしました（EFS + ACL）。", "강화 보호가 사용되었습니다(EFS + ACL).");
            Add("已解除增强保护（已解密并恢复默认 ACL）。", "已解除增強保護（已解密並還原預設 ACL）。", "Enhanced protection disabled (decrypted and default ACL restored).", "強化保護を解除しました（復号し、既定の ACL に戻しました）。", "강화 보호가 해제되었습니다(복호화 및 기본 ACL 복원).");
            Add("当前访问密码", "目前存取密碼", "Current access password", "現在のアクセスパスワード", "현재 접근 비밀번호");
            Add("新访问密码（4–128 个字符）", "新存取密碼（4–128 個字元）", "New access password (4–128 characters)", "新しいアクセスパスワード（4〜128 文字）", "새 접근 비밀번호(4~128자)");
            Add("再次输入新访问密码", "再次輸入新存取密碼", "Re-enter the new access password", "新しいアクセスパスワードを再入力", "새 접근 비밀번호 다시 입력");
            Add("新访问密码", "新存取密碼", "New access password", "新しいアクセスパスワード", "새 접근 비밀번호");
            Add("确认新访问密码", "確認新存取密碼", "Confirm new access password", "新しいアクセスパスワードを確認", "새 접근 비밀번호 확인");
            Add("保存新密码", "儲存新密碼", "Save new password", "新しいパスワードを保存", "새 비밀번호 저장");
            Add("当前访问密码不正确。", "目前的存取密碼不正確。", "The current access password is incorrect.", "現在のアクセスパスワードが正しくありません。", "현재 접근 비밀번호가 올바르지 않습니다.");
            Add("无法验证当前访问密码。", "無法驗證目前的存取密碼。", "Cannot verify the current access password.", "現在のアクセスパスワードを確認できません。", "현재 접근 비밀번호를 확인할 수 없습니다.");
            Add("两次输入的新密码不一致。", "兩次輸入的新密碼不一致。", "The two new passwords do not match.", "2 回入力した新しいパスワードが一致しません。", "두 번 입력한 새 비밀번호가 일치하지 않습니다.");
            Add("保存新密码失败：", "儲存新密碼失敗：", "Failed to save the new password: ", "新しいパスワードの保存に失敗しました：", "새 비밀번호 저장 실패: ");
            Add("访问密码已修改。没有单独密码的受保护文件夹从现在起使用新密码。", "存取密碼已修改。沒有個別密碼的受保護資料夾從現在起使用新密碼。", "The access password has been changed. Protected folders without their own password now use the new password.", "アクセスパスワードを変更しました。個別パスワードのない保護フォルダーはこれから新しいパスワードを使用します。", "접근 비밀번호가 변경되었습니다. 개별 비밀번호가 없는 보호된 폴더는 이제 새 비밀번호를 사용합니다.");
            Add("单独密码（4–128 个字符）", "個別密碼（4–128 個字元）", "Folder password (4–128 characters)", "個別パスワード（4〜128 文字）", "개별 비밀번호(4~128자)");
            Add("再次输入单独密码", "再次輸入個別密碼", "Re-enter the folder password", "個別パスワードを再入力", "개별 비밀번호 다시 입력");
            Add("受保护文件夹：", "受保護資料夾：", "Protected folder: ", "保護フォルダー：", "보호된 폴더: ");
            Add("单独密码", "個別密碼", "Folder password", "個別パスワード", "개별 비밀번호");
            Add("确认单独密码", "確認個別密碼", "Confirm folder password", "個別パスワードを確認", "개별 비밀번호 확인");
            Add("保存单独密码", "儲存個別密碼", "Save folder password", "個別パスワードを保存", "개별 비밀번호 저장");
            Add("两次输入的单独密码不一致。", "兩次輸入的個別密碼不一致。", "The two folder passwords do not match.", "2 回入力した個別パスワードが一致しません。", "두 번 입력한 개별 비밀번호가 일치하지 않습니다.");
            Add("保存单独密码失败：", "儲存個別密碼失敗：", "Failed to save the folder password: ", "個別パスワードの保存に失敗しました：", "개별 비밀번호 저장 실패: ");
            Add("已为所选文件夹设置单独密码。打开它时需要使用此单独密码。", "已為所選資料夾設定個別密碼。開啟它時需要使用此個別密碼。", "A folder password has been set for the selected folder. Use it when opening the folder.", "選択したフォルダーに個別パスワードを設定しました。開くときはこの個別パスワードを使用します。", "선택한 폴더에 개별 비밀번호를 설정했습니다. 열 때 이 개별 비밀번호를 사용합니다.");
            Add("清除单独密码？", "清除個別密碼？", "Clear the folder password?", "個別パスワードを削除しますか？", "개별 비밀번호를 지울까요?");
            Add("将清除以下文件夹的单独密码：\n\n{0}\n\n清除后，打开此文件夹将改用全局访问密码。继续？", "將清除以下資料夾的個別密碼：\n\n{0}\n\n清除後，開啟此資料夾將改用全域存取密碼。繼續？", "The folder password will be cleared for:\n\n{0}\n\nAfterwards, opening this folder uses the global access password. Continue?", "次のフォルダーの個別パスワードを削除します：\n\n{0}\n\n削除後、このフォルダーを開くときはグローバルアクセスパスワードを使用します。続行しますか？", "다음 폴더의 개별 비밀번호를 지웁니다:\n\n{0}\n\n지운 후 이 폴더를 열면 전역 접근 비밀번호를 사용합니다. 계속할까요?");
            Add("已清除单独密码；该文件夹将使用全局访问密码。", "已清除個別密碼；該資料夾將使用全域存取密碼。", "Folder password cleared; this folder will use the global access password.", "個別パスワードを削除しました。このフォルダーはグローバルアクセスパスワードを使用します。", "개별 비밀번호를 지웠습니다. 이 폴더는 전역 접근 비밀번호를 사용합니다.");
            Add("{0}不能为空", "{0}不能為空", "{0} cannot be empty", "{0} は空にできません", "{0}은(는) 비워 둘 수 없습니다");
            Add("{0}至少需要 4 个字符", "{0}至少需要 4 個字元", "{0} must be at least 4 characters", "{0} は 4 文字以上必要です", "{0}은(는) 4자 이상이어야 합니다");
            Add("{0}最多 128 个字符", "{0}最多 128 個字元", "{0} must be at most 128 characters", "{0} は 128 文字以内にしてください", "{0}은(는) 최대 128자입니다");
            Add("{0}不能包含控制字符", "{0}不能包含控制字元", "{0} cannot contain control characters", "{0} に制御文字は使用できません", "{0}에는 제어 문자를 포함할 수 없습니다");
            Add("密码", "密碼", "Password", "パスワード", "비밀번호");
            Add("无法写入配置文件。\r\n请通过已安装程序或快捷方式启动 {0}（当前进程可能以低权限运行）。", "無法寫入設定檔。\r\n請透過已安裝程式或捷徑啟動 {0}（目前處理程序可能以低權限執行）。", "Cannot write the configuration file.\r\nPlease start {0} via the installed program or shortcut (the current process may be running with low privileges).", "設定ファイルに書き込めません。\r\nインストール済みのプログラムまたはショートカットから {0} を起動してください（現在のプロセスは低い権限で実行されている可能性があります）。", "설정 파일을 쓸 수 없습니다.\r\n설치된 프로그램이나 바로 가기에서 {0}을(를) 시작하세요(현재 프로세스가 낮은 권한으로 실행 중일 수 있습니다).");
            Add("屏幕已被 MEIMAO-A FolderGuard 遮挡", "螢幕已被 MEIMAO-A FolderGuard 遮擋", "This screen is covered by MEIMAO-A FolderGuard", "この画面は MEIMAO-A FolderGuard により遮られています", "이 화면은 MEIMAO-A FolderGuard로 가려져 있습니다");
            Add("请在显示密码窗口的屏幕输入访问密码", "請在顯示密碼視窗的螢幕輸入存取密碼", "Enter the access password on the screen that shows the password window", "パスワード ウィンドウが表示されている画面でアクセスパスワードを入力してください", "비밀번호 창이 표시된 화면에서 접근 비밀번호를 입력하세요");
            Add("文件夹访问保护 · 访问受保护文件夹需要验证密码", "資料夾存取保護 · 存取受保護資料夾需要驗證密碼", "Folder access protection · The password is required to open protected folders", "フォルダー アクセス保護 · 保護フォルダーを開くにはパスワードが必要です", "폴더 액세스 보호 · 보호된 폴더를 열려면 비밀번호가 필요합니다");
            Add("输入访问密码", "輸入存取密碼", "Enter access password", "アクセスパスワードを入力", "접근 비밀번호 입력");
            Add("取消（返回上一级）", "取消（返回上一層）", "Cancel (go up one level)", "キャンセル（1 つ上の階層へ）", "취소(상위 단계로)");
            Add("解锁", "解鎖", "Unlock", "ロック解除", "잠금 해제");
            Add("按 Enter 解锁 · 按 Esc 返回上一级", "按 Enter 解鎖 · 按 Esc 返回上一層", "Press Enter to unlock · Press Esc to go up one level", "Enter でロック解除 · Esc で 1 つ上の階層へ", "Enter로 잠금 해제 · Esc로 상위 단계로");
            Add("© MEIMAO-A 版权所有", "© MEIMAO-A 版權所有", "© MEIMAO-A All rights reserved", "© MEIMAO-A All rights reserved", "© MEIMAO-A All rights reserved");
            Add("密码正确，正在解锁…", "密碼正確，正在解鎖…", "Password correct, unlocking…", "パスワードが正しいです。ロックを解除しています…", "비밀번호가 맞습니다. 잠금 해제 중…");
            Add("请输入访问密码", "請輸入存取密碼", "Enter the access password", "アクセスパスワードを入力してください", "접근 비밀번호를 입력하세요");
            Add("正在验证密码…", "正在驗證密碼…", "Verifying password…", "パスワードを確認中…", "비밀번호 확인 중…");
            Add("正在返回上一级…", "正在返回上一層…", "Going up one level…", "1 つ上の階層へ戻っています…", "상위 단계로 돌아가는 중…");
            Add("密码错误，正在返回上一级…", "密碼錯誤，正在返回上一層…", "Wrong password, going up one level…", "パスワードが違います。1 つ上の階層へ戻ります…", "비밀번호가 틀렸습니다. 상위 단계로 돌아가는 중…");
            Add("正在有软件录制视频", "正在有軟體錄製影片", "Screen recording detected", "画面録画ソフトが動作中です", "화면 녹화가 감지되었습니다");
            Add("保护已加强：受保护文件夹的上级目录也会被保护", "保護已加強：受保護資料夾的上層目錄也會受到保護", "Protection strengthened: the parent folder of protected folders is also protected", "保護を強化しました：保護フォルダーの親ディレクトリも保護されます", "보호 강화됨: 보호된 폴더의 상위 폴더도 보호됩니다");
            Add("录制提示", "錄製提示", "Recording notice", "録画の通知", "녹화 알림");
            Add("录制进程：{0} · 保护已扩大到受保护文件夹的上级目录", "錄製處理程序：{0} · 保護已擴大到受保護資料夾的上層目錄", "Recording process: {0} · Protection expanded to the parent folder of protected folders", "録画プロセス：{0} · 保護範囲が保護フォルダーの親ディレクトリまで広がりました", "녹화 프로세스: {0} · 보호 범위가 보호 폴더의 상위 폴더까지 넓어졌습니다");
            // ===== 更新（进度 / 静默更新 / 加速链接 / 用户卡片）=====
            Add("静默更新", "靜默更新", "Silent update", "サイレント更新", "조용한 업데이트");
            Add("后台下载并安装更新，完成后最小化启动", "背景下載並安裝更新，完成後最小化啟動", "Download and install updates in the background, then start minimized", "バックグラウンドで更新をダウンロード・インストールし、完了後は最小化して起動", "백그라운드에서 업데이트를 다운로드·설치하고 완료되면 최소화 상태로 시작");
            Add("• 默认通过加速网址（gh-proxy.com）下载，失败会自动回退；仍失败时可手动输入加速链接", "• 預設透過加速網址（gh-proxy.com）下載，失敗會自動退回；仍失敗時可手動輸入加速連結", "• Downloads through the acceleration URL (gh-proxy.com) by default, falling back automatically; if it still fails, enter an acceleration link manually", "• 既定では加速 URL（gh-proxy.com）でダウンロードし、失敗時は自動的にフォールバックします。それでも失敗した場合は加速リンクを手動で入力できます", "• 기본적으로 가속 URL(gh-proxy.com)로 다운로드하며 실패하면 자동으로 대체합니다. 그래도 실패하면 가속 링크를 직접 입력할 수 있습니다");
            Add("显示用户卡片", "顯示使用者卡片", "Show user card", "ユーザー カードを表示", "사용자 카드 표시");
            Add("关闭后不在左侧导航栏顶部显示头像与用户名卡片", "關閉後不在左側導覽列頂部顯示頭像與使用者名稱卡片", "Hide the avatar and username card at the top of the left navigation pane", "オフにすると左側ナビゲーション上部のアバターとユーザー名のカードを非表示にします", "끄면 왼쪽 탐색 창 상단의 아바타와 사용자 이름 카드를 숨깁니다");
            Add("启动时在后台自动下载并安装更新，完成后最小化启动", "啟動時在背景下載並自動安裝更新，完成後最小化啟動", "On startup, download and install updates in the background, then start minimized", "起動時にバックグラウンドで自動的に更新をダウンロード・インストールし、完了後は最小化して起動します", "시작 시 백그라운드에서 자동으로 업데이트를 다운로드·설치하고 완료되면 최소화 상태로 시작합니다");
            Add("正在连接下载源…", "正在連接下載來源…", "Connecting to download source…", "ダウンロード元に接続中…", "다운로드 소스에 연결 중…");
            Add("已取消下载。", "已取消下載。", "Download cancelled.", "ダウンロードをキャンセルしました。", "다운로드가 취소되었습니다.");
            Add("正在校验…", "正在校驗…", "Verifying…", "検証中…", "확인 중…");
            Add("校验失败，更新包可能已损坏。", "校驗失敗，更新包可能已損壞。", "Verification failed — the update package may be corrupted.", "検証に失敗しました。更新パッケージが破損している可能性があります。", "확인 실패 — 업데이트 패키지가 손상되었을 수 있습니다.");
            Add("正在启动更新程序…", "正在啟動更新程式…", "Starting the updater…", "アップデーターを起動中…", "업데이터 시작 중…");
            Add("无法启动更新程序：", "無法啟動更新程式：", "Cannot start the updater: ", "アップデーターを起動できません：", "업데이터를 시작할 수 없습니다: ");
            Add("请查看日志：", "請查看記錄：", "See the log: ", "ログを確認してください：", "로그를 확인하세요: ");
            Add("更新失败：", "更新失敗：", "Update failed: ", "更新に失敗しました：", "업데이트 실패: ");
            Add("已下载", "已下載", "Downloaded", "ダウンロード済み", "다운로드됨");
            Add("速度", "速度", "Speed", "速度", "속도");
            Add("剩余", "剩餘", "ETA", "残り", "남은 시간");
            Add("复制链接", "複製連結", "Copy link", "リンクをコピー", "링크 복사");
            Add("已复制", "已複製", "Copied", "コピーしました", "복사됨");
            Add("下载遇到问题：", "下載遇到問題：", "Download problem: ", "ダウンロードで問題が発生しました：", "다운로드 문제: ");
            Add("下载遇到问题", "下載遇到問題", "Download problem", "ダウンロードで問題が発生しました", "다운로드 문제");
            Add("GitHub 原链接", "GitHub 原始連結", "Original GitHub link", "GitHub の元のリンク", "GitHub 원본 링크");
            Add("加速网址（可更换）", "加速網址（可更換）", "Acceleration URL (changeable)", "加速 URL（変更可能）", "가속 URL(변경 가능)");
            Add("加速后的链接", "加速後的連結", "Accelerated link", "加速後のリンク", "가속된 링크");
            Add("确认下载", "確認下載", "Confirm download", "ダウンロードの確認", "다운로드 확인");
            Add("请输入加速网址。", "請輸入加速網址。", "Enter an acceleration URL.", "加速 URL を入力してください。", "가속 URL을 입력하세요.");
            // ===== 增强保护必须启用 / 后台加密 =====
            Add("必须启用", "必須啟用", "Required", "必須", "필수");
            Add("正在后台加密：{0}…", "正在背景加密：{0}…", "Encrypting in the background: {0}…", "バックグラウンドで暗号化中：{0}…", "백그라운드에서 암호화 중: {0}…");
            Add("已在后台启用增强保护（EFS + ACL）：{0}", "已在背景啟用增強保護（EFS + ACL）：{0}", "Enhanced protection enabled in the background (EFS + ACL): {0}", "バックグラウンドで強化保護を有効にしました（EFS + ACL）：{0}", "백그라운드에서 강화 보호가 사용되었습니다(EFS + ACL): {0}");
            Add("已添加受保护文件夹：{0}。正在后台加密…", "已新增受保護資料夾：{0}。正在背景加密…", "Protected folder added: {0}. Encrypting in the background…", "保護フォルダーを追加しました：{0}。バックグラウンドで暗号化中…", "보호된 폴더 추가됨: {0}. 백그라운드에서 암호화 중…");
            Add("正在后台加密：将使用 Windows EFS 加密文件内容并收紧 ACL（仅 NTFS）…", "正在背景加密：將使用 Windows EFS 加密檔案內容並收緊 ACL（僅 NTFS）…", "Encrypting in the background: file contents will be encrypted with Windows EFS and ACLs tightened (NTFS only)…", "バックグラウンドで暗号化中：Windows EFS でファイルの内容を暗号化し ACL を厳格化します（NTFS のみ）…", "백그라운드에서 암호화 중: Windows EFS로 파일 내용을 암호화하고 ACL을 강화합니다(NTFS 전용)…");
            Add("3. 添加文件夹后会在后台自动加密并收紧 ACL（EFS + ACL 增强保护必须启用）；还可为其设置单独密码。", "3. 新增資料夾後會在背景自動加密並收緊 ACL（EFS + ACL 增強保護必須啟用）；還可為其設定個別密碼。", "3. After adding a folder it is automatically encrypted and its ACL tightened in the background (EFS + ACL enhanced protection is required); you can also set a folder-specific password.", "3. フォルダーを追加すると、バックグラウンドで自動的に暗号化され ACL が厳格化されます（EFS + ACL 強化保護は必須）。個別パスワードも設定できます。", "3. 폴더를 추가하면 백그라운드에서 자동으로 암호화되고 ACL이 강화됩니다(EFS + ACL 강화 보호는 필수). 폴더별 비밀번호도 설정할 수 있습니다.");
            // ===== Windows 时钟风格定时 UI =====
            Add("按设定的时间自动关闭电脑", "依設定的時間自動關閉電腦", "Automatically shut down your PC at the set time", "設定した時刻に自動で電源をオフにします", "설정한 시간에 자동으로 컴퓨터를 종료합니다");
            Add("启用定时关机", "啟用定時關機", "Enable scheduled shutdown", "スケジュール終了を有効にする", "예약 종료 사용");
            Add("关闭后下面所有定时都不会生效", "關閉後下方所有定時都不會生效", "When off, none of the timers below will take effect", "オフにすると、以下のすべてのスケジュールが無効になります", "끄면 아래의 모든 예약이 적용되지 않습니다");
            Add("编辑", "編輯", "Edit", "編集", "편집");
            Add("添加定时关机", "新增定時關機", "Add a shutdown time", "シャットダウン時刻を追加", "종료 시간 추가");
            Add("编辑定时关机", "編輯定時關機", "Edit shutdown time", "シャットダウン時刻を編集", "종료 시간 편집");
            Add("选择重复的星期（不选 = 每天）", "選擇重複的星期（不選 = 每天）", "Choose the days to repeat (none = every day)", "繰り返す曜日を選択（未選択 = 毎日）", "반복할 요일 선택(선택 안 함 = 매일)");
            Add("还没有关机时间。点击下方「添加时间」创建第一个定时。", "還沒有關機時間。點擊下方「新增時間」建立第一個定時。", "No shutdown times yet. Click “Add time” below to create your first schedule.", "シャットダウン時刻がまだありません。下の「時間を追加」をクリックして最初のスケジュールを作成してください。", "종료 시간이 아직 없습니다. 아래의 '시간 추가'를 클릭하여 첫 예약을 만드세요.");
            Add("已停用", "已停用", "Off", "オフ", "사용 안 함");
            Add("启用此定时", "啟用此定時", "Enable this schedule", "このスケジュールを有効にする", "이 예약 사용");
            Add("下次：", "下次：", "Next: ", "次回：", "다음: ");
            Add("今天", "今天", "Today", "今日", "오늘");
            Add("明天", "明天", "Tomorrow", "明日", "내일");
            Add("一", "一", "Mon", "月", "월");
            Add("二", "二", "Tue", "火", "화");
            Add("三", "三", "Wed", "水", "수");
            Add("四", "四", "Thu", "木", "목");
            Add("五", "五", "Fri", "金", "금");
            Add("六", "六", "Sat", "土", "토");
            Add("日", "日", "Sun", "日", "일");
            Add("每周", "每週", "Every ", "毎週", "매주 ");
            Add("、", "、", ", ", "、", ", ");
            Add("定时任务", "定時任務", "Scheduled tasks", "スケジュール タスク", "예약 작업");
            // ===== A+B 加密锁定 / 通知 / 摄像头 =====
            Add("加密锁定访问", "加密鎖定存取", "Encrypted access lock", "暗号化アクセス ロック", "암호화 접근 잠금");
            Add("已解锁", "已解鎖", "Unlocked", "ロック解除済み", "잠금 해제됨");
            Add("已锁定", "已鎖定", "Locked", "ロック中", "잠김");
            Add("解锁访问", "解鎖存取", "Unlock access", "アクセスを解除", "접근 잠금 해제");
            Add("加密并重新锁定", "加密並重新鎖定", "Encrypt and lock again", "暗号化して再ロック", "암호화 후 다시 잠금");
            Add("正在用密码派生密钥解密并解锁访问…", "正在以密碼派生金鑰解密並解鎖存取…", "Decrypting with the password-derived key and unlocking access…", "パスワードから派生したキーで復号し、アクセスを解除中…", "비밀번호 파생 키로 복호화하고 접근 잠금을 해제하는 중…");
            Add("已解锁访问。用完请点击「加密并重新锁定」。", "已解鎖存取。用完請點擊「加密並重新鎖定」。", "Access unlocked. When done, click “Encrypt and lock again”.", "アクセスを解除しました。使い終わったら「暗号化して再ロック」をクリックしてください。", "접근 잠금이 해제되었습니다. 사용 후 '암호화 후 다시 잠금'을 클릭하세요.");
            Add("解锁失败：", "解鎖失敗：", "Unlock failed: ", "解除に失敗しました：", "잠금 해제 실패: ");
            Add("解锁失败", "解鎖失敗", "Unlock failed", "解除失敗", "잠금 해제 실패");
            Add("正在加密并重新锁定…", "正在加密並重新鎖定…", "Encrypting and re-locking…", "暗号化して再ロック中…", "암호화 후 다시 잠그는 중…");
            Add("已加密并重新锁定。", "已加密並重新鎖定。", "Encrypted and re-locked.", "暗号化して再ロックしました。", "암호화 후 다시 잠갔습니다.");
            Add("加密完成", "加密完成", "Encryption complete", "暗号化完了", "암호화 완료");
            Add("已完成加密并重新锁定所有受保护文件夹。", "已完成加密並重新鎖定所有受保護資料夾。", "All protected folders have been encrypted and re-locked.", "すべての保護フォルダーを暗号化して再ロックしました。", "모든 보호 폴더를 암호화하고 다시 잠갔습니다.");
            Add("加密失败：", "加密失敗：", "Encryption failed: ", "暗号化に失敗しました：", "암호화 실패: ");
            Add("加密失败", "加密失敗", "Encryption failed", "暗号化失敗", "암호화 실패");
            Add("已完成加密并锁定：{0}", "已完成加密並鎖定：{0}", "Encrypted and locked: {0}", "暗号化してロックしました：{0}", "암호화 및 잠금 완료: {0}");
            Add("访问密码已修改，但重新加密失败：", "存取密碼已修改，但重新加密失敗：", "Password changed, but re-encryption failed: ", "パスワードは変更されましたが、再暗号化に失敗しました：", "비밀번호는 변경되었지만 다시 암호화하지 못했습니다: ");
            Add("尚未验证访问密码，无法加密。", "尚未驗證存取密碼，無法加密。", "Access password not verified; cannot encrypt.", "アクセス パスワードが未確認のため暗号化できません。", "접근 비밀번호가 확인되지 않아 암호화할 수 없습니다.");
            Add("尚未验证访问密码，请重新进入文件夹保护页面。", "尚未驗證存取密碼，請重新進入資料夾保護頁面。", "Access password not verified. Please re-enter the folder protection page.", "アクセス パスワードが未確認です。フォルダー保護ページに再度入ってください。", "접근 비밀번호가 확인되지 않았습니다. 폴더 보호 페이지에 다시 들어가세요.");
            Add("解密失败", "解密失敗", "Decryption failed", "復号失敗", "복호화 실패");
            Add("缺少密钥，无法加密。", "缺少金鑰，無法加密。", "Missing key; cannot encrypt.", "キーがないため暗号化できません。", "키가 없어 암호화할 수 없습니다.");
            Add("更新失败", "更新失敗", "Update failed", "更新失敗", "업데이트 실패");
            Add("已成功更新到 {0}。", "已成功更新至 {0}。", "Successfully updated to {0}.", "{0} に正常に更新しました。", "{0}(으)로 성공적으로 업데이트했습니다.");
            Add("静默更新失败，已回退到手动更新提示。", "靜默更新失敗，已退回手動更新提示。", "Silent update failed; falling back to the manual update prompt.", "サイレント更新に失敗したため、手動更新の案内に切り替えました。", "조용한 업데이트 실패 — 수동 업데이트 안내로 전환했습니다.");
            Add("已临时解锁：受保护文件夹已用密码派生密钥解密并恢复访问。用完请点击「加密并重新锁定」，或 10 分钟后自动重新加密。", "已臨時解鎖：受保護資料夾已用密碼派生金鑰解密並恢復存取。用完請點擊「加密並重新鎖定」，或 10 分鐘後自動重新加密。", "Temporarily unlocked: protected folders have been decrypted with the password-derived key and access restored. When done, click “Encrypt and lock again”; otherwise they will be re-encrypted automatically after 10 minutes.", "一時的に解除中：保護フォルダーはパスワード派生キーで復号され、アクセスが復元されています。使い終わったら「暗号化して再ロック」をクリックするか、10 分後に自動で再暗号化されます。", "임시로 잠금 해제됨: 보호 폴더가 비밀번호 파생 키로 복호화되어 접근이 복원되었습니다. 사용 후 '암호화 후 다시 잠금'을 클릭하거나 10분 후 자동으로 다시 암호화됩니다.");
            Add("已硬锁定：未解锁时任何程序都无法读取或复制受保护文件夹；文件内容由密码派生密钥（PBKDF2 + AES-256-GCM）加密保存，解锁后临时解密。", "已硬鎖定：未解鎖時任何程式都無法讀取或複製受保護資料夾；檔案內容由密碼派生金鑰（PBKDF2 + AES-256-GCM）加密保存，解鎖後臨時解密。", "Hard-locked: while locked no program can read or copy protected folders; file contents are encrypted with a password-derived key (PBKDF2 + AES-256-GCM) and decrypted temporarily after unlocking.", "ハード ロック中：ロック中はどのプログラムも保護フォルダーを読み取り・コピーできません。ファイルの内容はパスワード派生キー（PBKDF2 + AES-256-GCM）で暗号化して保存され、解除後に一時的に復号されます。", "강제 잠금 상태: 잠금 중에는 어떤 프로그램도 보호 폴더를 읽거나 복사할 수 없습니다. 파일 내용은 비밀번호 파생 키(PBKDF2 + AES-256-GCM)로 암호화되며 잠금 해제 후 임시로 복호화됩니다.");
            Add("查看摄像头画面，可随时切换要查看的摄像头", "查看攝影機畫面，可隨時切換要查看的攝影機", "View camera feeds and switch between cameras at any time", "カメラの映像を表示し、いつでも表示するカメラを切り替えられます", "카메라 화면을 보고 언제든지 볼 카메라를 전환할 수 있습니다");
            Add("选择摄像头", "選擇攝影機", "Select camera", "カメラを選択", "카메라 선택");
            Add("刷新列表", "重新整理清單", "Refresh list", "一覧を更新", "목록 새로 고침");
            Add("开始预览", "開始預覽", "Start preview", "プレビュー開始", "미리 보기 시작");
            Add("停止预览", "停止預覽", "Stop preview", "プレビュー停止", "미리 보기 중지");
            Add("正在查找摄像头…", "正在尋找攝影機…", "Looking for cameras…", "カメラを検索中…", "카메라를 찾는 중…");
            Add("找到 {0} 个摄像头。", "找到 {0} 個攝影機。", "Found {0} camera(s).", "{0} 台のカメラが見つかりました。", "카메라 {0}개를 찾았습니다.");
            Add("未找到摄像头设备。请检查摄像头是否连接、被禁用，以及 Windows 隐私设置是否允许访问摄像头。", "找不到攝影機裝置。請檢查攝影機是否已連接、被停用，以及 Windows 隱私權設定是否允許存取攝影機。", "No camera device found. Check whether the camera is connected or disabled, and whether Windows privacy settings allow camera access.", "カメラ デバイスが見つかりません。カメラが接続されているか、無効になっていないか、Windows のプライバシー設定でカメラへのアクセスが許可されているか確認してください。", "카메라 장치를 찾을 수 없습니다. 카메라가 연결되어 있는지, 비활성화되지 않았는지, Windows 개인 정보 설정에서 카메라 접근이 허용되어 있는지 확인하세요.");
            Add("查找摄像头失败：", "尋找攝影機失敗：", "Failed to find cameras: ", "カメラの検索に失敗しました：", "카메라 검색 실패: ");
            Add("预览已停止。", "預覽已停止。", "Preview stopped.", "プレビューを停止しました。", "미리 보기가 중지되었습니다.");
            Add("请先选择一个摄像头。", "請先選擇一個攝影機。", "Select a camera first.", "先にカメラを選択してください。", "먼저 카메라를 선택하세요.");
            Add("正在启动摄像头：{0}…", "正在啟動攝影機：{0}…", "Starting camera: {0}…", "カメラを起動中：{0}…", "카메라 시작 중: {0}…");
            Add("正在预览：{0}", "正在預覽：{0}", "Previewing: {0}", "プレビュー中：{0}", "미리 보기: {0}");
            Add("启动摄像头失败：", "啟動攝影機失敗：", "Failed to start camera: ", "カメラの起動に失敗しました：", "카메라 시작 실패: ");
            Add("请检查 Windows 设置 → 隐私和安全性 → 摄像头，确认已允许桌面应用访问摄像头。", "請檢查 Windows 設定 → 隱私權與安全性 → 攝影機，確認已允許桌面應用程式存取攝影機。", "Check Windows Settings → Privacy & security → Camera and make sure desktop apps are allowed to access the camera.", "Windows の設定 → プライバシーとセキュリティ → カメラ で、デスクトップ アプリのカメラ アクセスが許可されているか確認してください。", "Windows 설정 → 개인 정보 및 보안 → 카메라에서 데스크톱 앱의 카메라 접근이 허용되어 있는지 확인하세요.");
            Add("选择摄像头后点击「开始预览」", "選擇攝影機後點擊「開始預覽」", "Select a camera, then click “Start preview”", "カメラを選択して「プレビュー開始」をクリックしてください", "카메라를 선택한 다음 '미리 보기 시작'을 클릭하세요");
            Add("如摄像头无法打开，请检查 Windows 设置 → 隐私和安全性 → 摄像头，确认已允许桌面应用访问摄像头。", "如攝影機無法開啟，請檢查 Windows 設定 → 隱私權與安全性 → 攝影機，確認已允許桌面應用程式存取攝影機。", "If the camera cannot be opened, check Windows Settings → Privacy & security → Camera and make sure desktop apps are allowed to access the camera.", "カメラを開けない場合は、Windows の設定 → プライバシーとセキュリティ → カメラ でデスクトップ アプリのアクセスが許可されているか確認してください。", "카메라를 열 수 없다면 Windows 설정 → 개인 정보 및 보안 → 카메라에서 데스크톱 앱 접근이 허용되어 있는지 확인하세요.");
            // ===== 静默更新定义 / ACL 修复 =====
            Add("开机自启动后在后台检查更新，检测到新版本时自动在后台更新", "開機自啟動後在背景檢查更新，偵測到新版本時自動在背景更新", "After auto-start at boot, check for updates in the background and update automatically when a new version is found", "スタートアップ起動後にバックグラウンドで更新を確認し、新しいバージョンを検出したら自動的にバックグラウンドで更新します", "부팅 시 자동 시작 후 백그라운드에서 업데이트를 확인하고 새 버전이 감지되면 자동으로 백그라운드에서 업데이트합니다");
            Add("无法修改文件夹权限", "無法修改資料夾權限", "Cannot modify folder permissions", "フォルダーのアクセス許可を変更できません", "폴더 권한을 변경할 수 없습니다");
            Add("无法修改以下文件夹的访问权限（ACL），通常是因为该文件夹的所有者不是当前用户，需要管理员权限才能修复：\n\n{0}\n\n是否以管理员身份重置该文件夹的权限并重试？", "無法修改以下資料夾的存取權限（ACL），通常是因為該資料夾的擁有者不是目前使用者，需要系統管理員權限才能修復：\n\n{0}\n\n是否以系統管理員身分重設該資料夾的權限並重試？", "Cannot modify the access permissions (ACL) of the following folder. This usually happens when the folder is owned by another user, and administrator rights are required to fix it:\n\n{0}\n\nReset this folder's permissions as administrator and retry?", "次のフォルダーのアクセス許可（ACL）を変更できません。通常、フォルダーの所有者が現在のユーザーではないためで、修復には管理者権限が必要です：\n\n{0}\n\n管理者としてこのフォルダーのアクセス許可をリセットして再試行しますか？", "다음 폴더의 접근 권한(ACL)을 변경할 수 없습니다. 보통 폴더 소유자가 현재 사용자가 아니기 때문이며, 관리자 권한이 있어야 고칠 수 있습니다:\n\n{0}\n\n관리자 권한으로 이 폴더의 권한을 재설정하고 다시 시도하시겠습니까?");
            Add("以管理员身份修复", "以系統管理員身分修復", "Repair as administrator", "管理者として修復", "관리자 권한으로 복구");
            Add("正在以管理员身份重置权限…", "正在以系統管理員身分重設權限…", "Resetting permissions as administrator…", "管理者としてアクセス許可をリセット中…", "관리자 권한으로 권한을 재설정하는 중…");
            Add("重置权限失败：", "重設權限失敗：", "Failed to reset permissions: ", "アクセス許可のリセットに失敗しました：", "권한 재설정 실패: ");
            Add("重置权限失败", "重設權限失敗", "Failed to reset permissions", "アクセス許可のリセット失敗", "권한 재설정 실패");
            Add("已重置权限，正在重新加密…", "已重設權限，正在重新加密…", "Permissions reset; re-encrypting…", "アクセス許可をリセットしました。再暗号化中…", "권한을 재설정했습니다. 다시 암호화하는 중…");
        }

        private static void Add(string zh, string tw, string en, string ja, string ko)
        {
            Dict[zh] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ZhTW] = tw,
                [En] = en,
                [Ja] = ja,
                [Ko] = ko
            };
        }
    }
}
