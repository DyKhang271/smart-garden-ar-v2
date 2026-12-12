using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Util;
using TMPro;
using UnityEngine;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        string rosterSignature, editingId, createRequest, markerPlant;
        bool savingPlant, markerLoading, plantActionsExpanded;
        string plantActionsId;
        const int MapColumns = 2, MapPageSize = MapColumns * 2;
        const int MapPinWidth = 456, MapPinHeight = 196, MapColumnStep = 480, MapRowStep = 216;
        int formGeneration, mapPage, mapPageCount;
        AvailableDevice originalDevice, chosenDevice;
        DateTimeOffset? originalBoundAt;
        CancellationTokenSource deviceScan;
        bool choosingDevice;
        Texture2D markerTexture;
        byte[] markerPng;
        int markerGeneration;
        void EnsurePlantManagement()
        {
            var garden = C<RectTransform>("GardenContent");
            if (!nodes.ContainsKey("AddPlant"))
            {
                foreach (var child in garden.Cast<Transform>().ToArray()) RemoveGardenChild(child);
                BuildGarden(garden); Collect();
            }
            if (nodes.ContainsKey("PlantForm")) return;
            var safe = C<RectTransform>("SafeArea");
            var overlay = Box(safe, "PlantForm", 0, 0, 1080, 1920, Palette.Paper, 0); Stretch(overlay);
            BuildMobilePlantForm(overlay);
            var markerRoot = Box(safe, "MarkerSheet", 0, 0, 1080, 1920, Palette.Paper, 0); Stretch(markerRoot);
            var markerHeader = Node(markerRoot, "MarkerSheetHeader", 0, 0, 1080, 144);
            Button(markerHeader, "CloseMarkerSheet", "", 48, 0, 144, 144, Palette.Raised, Palette.Ink);
            Label(markerHeader, "MarkerSheetTitle", "Marker của cây", 230, 36, 802, 140, 42, Palette.Ink, true);
            var sheet = Scroll(markerRoot, "MarkerSheetScroll", 1740);
            Label(sheet, "MarkerSheetIdentity", "", 48, 190, 984, 64, 30, Palette.Muted);
            var image = Node(sheet, "MarkerImage", 140, 290, 800, 800).gameObject.AddComponent<UnityEngine.UI.RawImage>();
            image.color = Color.white; image.raycastTarget = false;
            Label(sheet, "MarkerPrintHelp", "In PDF ở 100%, cắt theo dấu góc thành hình 8 × 8 cm. Dán phẳng, tránh bóng và nếp gấp. PNG là toàn bộ ảnh AR, không cắt riêng phần giữa.", 48, 1140, 984, 190, 32, Palette.Muted);
            Label(sheet, "MarkerSheetStatus", "", 48, 1360, 984, 100, 30, Palette.Green);
            Button(sheet, "SaveMarkerPdf", "Lưu PDF để in", 48, 1480, 462, 144, Palette.Green, Color.white, 32);
            Button(sheet, "SaveMarkerPng", "Lưu ảnh PNG", 546, 1480, 486, 144, Color.white, Palette.Green, 32);
            sheet.sizeDelta = new Vector2(0, 1840);
            var detail = C<RectTransform>("DetailContent");
            var manage = Node(detail, "ManagePlant", 48, 3100, 984, 360);
            Button(manage, "ViewPlantMarker", "Mã chậu để in", 0, 0, 984, 144, Palette.Green, Color.white, 32);
            Button(manage, "PlantActionsToggle", "Chỉnh sửa", 0, 168, 984, 144, Palette.Raised, Palette.Ink, 36);
            Button(manage, "EditPlant", "Sửa thông tin", 0, 336, 462, 144, Palette.Raised, Palette.Ink, 36);
            Button(manage, "DeletePlant", "Xóa cây", 498, 336, 486, 144, Palette.Raised, Palette.Red, 36);
            Collect();
            C<TMP_InputField>("PlantNameInput").characterLimit = 80; C<TMP_InputField>("PlantNameInput").richText = false;
            C<TMP_InputField>("PlantNameInput").onValueChanged.AddListener(_ => { if (!savingPlant) Text("PlantFormError", ""); });
            Bind("AddPlant", () => OpenPlantForm(null)); Bind("EditPlant", () => OpenPlantForm(selected));
            Bind("PlantActionsToggle", () => { plantActionsExpanded = !plantActionsExpanded; Render(); });
            Bind("DeletePlant", ConfirmArchive); Bind("ViewPlantMarker", () => _ = ShowMarker(selected));
            Bind("PlantDeviceChoice", () => _ = ScanPlantDevices());
            Bind("PlantDeviceSkip", () =>
            {
                if (savingPlant) return;
                if (choosingDevice) SelectPlantDevice(chosenDevice, deviceScan == null);
                else SelectPlantDevice(chosenDevice == originalDevice ? null : originalDevice, true);
            });
            Bind("CancelPlantForm", ClosePlantForm); Bind("PlantFormBack", ClosePlantForm);
            Bind("SavePlantForm", () => _ = SavePlantForm());
            Bind("CloseMarkerSheet", CloseMarkerSheet);
            Bind("SaveMarkerPdf", () => ExportMarker(true)); Bind("SaveMarkerPng", () => ExportMarker(false));
            Set("PlantForm", false); Set("MarkerSheet", false);
        }
        void ClosePlantForm()
        {
            if (savingPlant) return;
            if (choosingDevice) { SelectPlantDevice(chosenDevice); return; }
            ++formGeneration;
            C<TMP_InputField>("PlantNameInput").DeactivateInputField();
            Set("PlantForm", false);
        }
        public void OpenPlantForm(string id)
        {
            if (savingPlant || app == null || !(app.Api is IPlantManagementApi)) return;
            editingId = id; createRequest = Guid.NewGuid().ToString();
            var p = store.Plant(id);
            originalDevice = p?.DeviceId == null ? null : new AvailableDevice { Id = p.DeviceId };
            originalBoundAt = p?.DeviceBoundAt;
            Text("PlantFormTitle", id == null ? "Thêm cây" : "Sửa cây"); Text("PlantFormError", "");
            Text("PlantFormNote", app.Config.useMock ? "Vườn mẫu · Chỉ lưu trên máy này." : id == null ? "Mỗi cây có mã riêng để in và dán lên chậu." : "Đổi tên hay cảm biến vẫn giữ mã chậu.");
            C<TMP_InputField>("PlantNameInput").text = p?.Name ?? "";
            Set("PlantForm", true);
            SelectPlantDevice(originalDevice);
            RefreshMobileLayout();
            C<UnityEngine.UI.ScrollRect>("PlantFormScroll").verticalNormalizedPosition = 1;
        }

        bool PlantBindingUnchanged()
        {
            if (editingId == null) return true;
            var p = store.Plant(editingId);
            if (p != null && p.DeviceId == originalDevice?.Id && p.DeviceBoundAt == originalBoundAt) return true;
            ShowPlantFormError("Thông tin ghép cảm biến đã đổi. Hãy đóng và mở lại Sửa cây.");
            return false;
        }

        static string SoilPreview(AvailableDevice device) => device.Soil.HasValue
            ? "Độ ẩm đất " + TimeFmt.Metric(device.Soil, "%")
            : device.SoilRaw.HasValue ? "Số đo thô " + device.SoilRaw.Value : "Chưa có số đo độ ẩm";

        void ClearDeviceScan()
        {
            ++formGeneration;
            deviceScan?.Cancel();
            deviceScan = null;
            var results = C<RectTransform>("PlantDeviceResults");
            if (results.childCount == 0) return;
            foreach (var row in results.Cast<Transform>().ToArray()) RemoveGardenChild(row);
            Collect();
        }

        void ShowDeviceChoice(string title, string help, string action, string skip)
        {
            Text("PlantDeviceLabel", title);
            Text("PlantDeviceHelp", help); Set("PlantDeviceHelp", !string.IsNullOrEmpty(help));
            Text("PlantDeviceChoiceText", action ?? "Đang tìm…");
            C<UnityEngine.UI.Button>("PlantDeviceChoice").interactable = action != null;
            Text("PlantDeviceSkipText", skip ?? ""); Set("PlantDeviceSkip", skip != null);
            C<UnityEngine.UI.Button>("SavePlantForm").interactable = !choosingDevice;
            LayoutPlantFormContent();
            if (!choosingDevice || C<TMP_InputField>("PlantNameInput").isFocused) return;
            var scroll = C<UnityEngine.UI.ScrollRect>("PlantFormScroll");
            scroll.StopMovement();
            float top = -C<RectTransform>("PlantFormDeviceGroup").anchoredPosition.y - 8 * mobileUnit;
            float limit = Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height);
            scroll.content.anchoredPosition = new Vector2(0, Mathf.Clamp(top, 0, limit));
        }

        void SelectPlantDevice(AvailableDevice device, bool skipped = false)
        {
            ClearDeviceScan();
            choosingDevice = false;
            chosenDevice = device;
            if (device != null)
                ShowDeviceChoice(device.DisplayName, device == originalDevice ? "Đã ghép với cây này." : SoilPreview(device) + " · Lưu cây để ghép.",
                    "Đổi cảm biến", device == originalDevice ? "Bỏ ghép" : originalDevice == null ? "Ghép sau" : "Giữ kênh cũ");
            else if (originalDevice != null)
                ShowDeviceChoice("Bỏ ghép khi lưu cây", originalDevice.DisplayName, "Tìm cảm biến", "Giữ kênh cũ");
            else if (skipped)
                ShowDeviceChoice("Chưa ghép cảm biến", "Có thể ghép sau trong Sửa cây.", "Tìm cảm biến", null);
            else
                ShowDeviceChoice("Đã lắp cảm biến đất?", "Vẫn chụp lá và dùng AR khi chưa ghép.", "Tìm cảm biến", "Ghép sau");
        }

        async Task ScanPlantDevices()
        {
            if (savingPlant || deviceScan != null || !(app?.Api is IPlantManagementApi management) || !PlantBindingUnchanged()) return;
            ClearDeviceScan();
            choosingDevice = true;
            C<TMP_InputField>("PlantNameInput").DeactivateInputField();
            Text("PlantFormError", "");
            ShowDeviceChoice("Cảm biến đất", "Đang kiểm tra các kênh trong vườn.", null, "Hủy tìm");
            int generation = formGeneration;
            var source = store; var api = app.Api;
            bool Current() => this && app && generation == formGeneration && nodes["PlantForm"].activeSelf &&
                store == source && app.Store == source && app.Api == api;
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, app.Token);
            deviceScan = request;
            ApiResult<List<AvailableDevice>> devices;
            try
            {
                devices = await management.AvailableDevices(request.Token);
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { return; }
            catch (Exception) { devices = ApiResult<List<AvailableDevice>>.Fail("NETWORK", "Không tìm được cảm biến. Hãy kiểm tra mạng."); }
            finally { if (deviceScan == request) deviceScan = null; }
            if (!Current() || request.IsCancellationRequested) return;
            if (!PlantBindingUnchanged()) { SelectPlantDevice(chosenDevice); return; }
            string back = chosenDevice == null && originalDevice == null ? "Ghép sau" : "Quay lại";
            if (devices == null || devices.Ok && (devices.Value == null || devices.Value.Any(d => string.IsNullOrWhiteSpace(d?.Id))))
                devices = ApiResult<List<AvailableDevice>>.Fail("INVALID_RESPONSE", "Không đọc được danh sách cảm biến.");
            if (!devices.Ok || devices.Value.Count == 0)
            {
                string message = !devices.Ok ? devices.Error.Message : app.Config.useMock
                    ? "Đang dùng vườn mẫu. Hãy chuyển sang vườn thật hoặc ghép sau."
                    : "Tất cả các kênh đã ghép với cây khác.";
                ShowDeviceChoice("Chưa có kênh để ghép", message, "Quét lại", back);
                return;
            }
            var results = C<RectTransform>("PlantDeviceResults");
            foreach (var device in devices.Value)
            {
                var row = Button(results, "PlantDeviceOption" + results.childCount, device.DisplayName + "\n" + SoilPreview(device),
                    0, 0, 984, Palette.MobileTouchHeight, Palette.Recessed, Palette.Ink, 42);
                row.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.Glass, 38);
                row.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() =>
                {
                    if (Current() && PlantBindingUnchanged()) SelectPlantDevice(device);
                });
            }
            Collect();
            ShowDeviceChoice("Chọn kênh cho cây", "", "Quét lại", back);
        }
        async Task SavePlantForm()
        {
            if (savingPlant || choosingDevice || !(app?.Api is IPlantManagementApi management) || !PlantBindingUnchanged()) return;
            var name = C<TMP_InputField>("PlantNameInput").text.Trim();
            if (name.Length < 1 || name.Length > 80 || name.Any(char.IsControl)) { ShowPlantFormError("Nhập tên cây từ 1 đến 80 ký tự."); return; }
            savingPlant = true; C<UnityEngine.UI.Button>("SavePlantForm").interactable = false; C<UnityEngine.UI.Button>("CancelPlantForm").interactable = false;
            C<UnityEngine.UI.Button>("PlantFormBack").interactable = false;
            C<TMP_InputField>("PlantNameInput").interactable = false; C<UnityEngine.UI.Button>("PlantDeviceChoice").interactable = false;
            C<UnityEngine.UI.Button>("PlantDeviceSkip").interactable = false;
            Text("SavePlantFormText", "Đang lưu…"); Text("PlantFormError", ""); var id = editingId; var source = store; var api = app.Api;
            try
            {
                var p = store.Plant(id);
                var value = new PlantEdit { Name = name, DeviceId = chosenDevice?.Id, Map = p?.Map ?? NextMapPosition(), RequestId = id == null ? createRequest : null, Original = p };
                var result = await management.SavePlant(id, value, lifetime.Token);
                if (!this || store != source || app.Api != api) return;
                if (!result.Ok) { ShowPlantFormError(result.Error.Message + (result.Error.Code == "NETWORK" ? " Bấm Lưu lại để kiểm tra cùng yêu cầu." : "")); return; }
                if (!app.ApplyPlantMutation(source, result.Value)) return;
                await app.Refresh(lifetime.Token); if (!this || store != source || app.Api != api) return; selected = result.Value.Id; NavigationState.SelectedPlantId = selected;
                Set("PlantForm", false); Navigate("Detail"); Render();
                Toast("Đã lưu cây. Marker của cây luôn tải lại được.");
                if (id == null) await ShowMarker(selected);
            }
            catch (OperationCanceledException) { }
            catch (System.IO.IOException) { ShowPlantFormError("Không lưu được dữ liệu trên máy. Hãy thử lại."); }
            finally
            {
                savingPlant = false;
                if (this)
                {
                    Text("SavePlantFormText", "Lưu cây");
                    C<UnityEngine.UI.Button>("SavePlantForm").interactable = true;
                    C<UnityEngine.UI.Button>("CancelPlantForm").interactable = true;
                    C<UnityEngine.UI.Button>("PlantFormBack").interactable = true;
                    C<TMP_InputField>("PlantNameInput").interactable = true;
                    C<UnityEngine.UI.Button>("PlantDeviceChoice").interactable = true;
                    C<UnityEngine.UI.Button>("PlantDeviceSkip").interactable = true;
                }
            }
        }
        bool UnsafeToArchive(string id) => store.Busy(id) || store.AwaitingStop(id) || store.PumpPending(id, "on") || store.PumpPending(id, "off") || store.PumpUncertain(id) || store.Plant(id)?.Latest?.PumpOn == true;
        void ConfirmArchive()
        {
            var p = store.Plant(selected); if (p == null) return;
            if (UnsafeToArchive(p.Id)) { Toast("Chưa xác nhận bơm đã dừng. Hãy bấm Dừng bơm và chờ xác nhận rồi xóa."); return; }
            var id = p.Id;
            CloseModal();
            Text("ModalTitle", "Xóa cây?"); Text("ModalText", "Xóa “" + p.Name + "” khỏi khu vườn?\n\nMarker này sẽ không được dùng lại. Lịch sử trên máy chủ được giữ. Ảnh riêng của cây khác không thay đổi.");
            Finish("ModalConfirm", Palette.Danger, SurfaceFinish.Glass, 48);
            Text("ModalConfirmText", "Xóa cây");
            C<TMP_Text>("ModalConfirmText").color = Palette.OnDanger;
            Set("ModalConfirm", true); confirmAction = () => _ = Archive(id); FitDialog(true); Set("Modal", true);
        }
        async Task Archive(string id)
        {
            if (savingPlant || !(app.Api is IPlantManagementApi management)) return;
            savingPlant = true; var source = store; var api = app.Api;
            try
            {
                if (UnsafeToArchive(id)) { Toast("Hãy dừng bơm và chờ xác nhận rồi xóa."); return; }
                var result = await management.ArchivePlant(id, lifetime.Token);
                if (!this || store != source || app.Api != api) return;
                if (!result.Ok) { Toast(result.Error.Message); return; }
                if (!app.ApplyPlantMutation(source, null, id)) return;
                await app.Refresh(lifetime.Token); if (!this || store != source || app.Api != api) return; selected = store.Plants.FirstOrDefault()?.Id; NavigationState.SelectedPlantId = selected;
                Navigate("Garden"); Render(); Toast("Đã xóa cây khỏi vườn.");
            }
            catch (OperationCanceledException) { }
            finally { savingPlant = false; }
        }
        void CloseMarkerSheet()
        {
            ++markerGeneration;
            markerPlant = null;
            markerLoading = false;
            Set("MarkerSheet", false);
            ClearMarkerPreview();
        }

        void ClearMarkerPreview()
        {
            C<UnityEngine.UI.RawImage>("MarkerImage").texture = null;
            if (markerTexture) Destroy(markerTexture);
            markerTexture = null;
            markerPng = null;
        }

        bool OwnsMarkerSheet(GardenStore source, string id, string marker, int generation, bool mock) =>
            this && app && app.Store == source && app.Config.useMock == mock && store == source &&
            markerPlant == id && markerGeneration == generation && store.Plant(id)?.MarkerId == marker;

        void SetMarkerSaveButtons(bool ready)
        {
            C<UnityEngine.UI.Button>("SaveMarkerPdf").interactable = ready;
            C<UnityEngine.UI.Button>("SaveMarkerPng").interactable = ready;
        }

        bool BlockRejectedMarkerSheet()
        {
            if (markerPlant == null || !app || app.Config.useMock || store.Access != GardenAccess.Rejected) return false;
            if (markerTexture || markerLoading)
            {
                ++markerGeneration;
                markerLoading = false;
                ClearMarkerPreview();
            }
            SetMarkerSaveButtons(false);
            Text("MarkerSheetStatus", "Không có quyền truy cập vườn này. Hãy kiểm tra kết nối và mở lại mã chậu.");
            return true;
        }

        async Task ShowMarker(string id)
        {
            if (app == null) return;
            var source = store;
            var plant = source.Plant(id);
            if (plant == null) return;
            var marker = plant.MarkerId;
            int generation = ++markerGeneration;
            bool mock = app.Config.useMock;
            ClearMarkerPreview();
            markerLoading = true;
            markerPlant = id;
            Set("MarkerSheet", true);
            Text("MarkerSheetTitle", plant.Name);
            C<UnityEngine.UI.ScrollRect>("MarkerSheetScroll").verticalNormalizedPosition = 1;
            SetMarkerSaveButtons(false);
            Text("MarkerSheetIdentity", (marker ?? "Chưa cấp mã") + " · " + MarkerExport.ModeName(mock));
            Text("MarkerPrintHelp", "In PDF ở 100%, cắt theo dấu góc để được hình 8 × 8 cm. Nếu in PNG, đặt toàn bộ ảnh rộng 8 cm. Dán phẳng và quét trong đúng vườn.");
            if (BlockRejectedMarkerSheet()) return;
            Text("MarkerSheetStatus", "Đang tải ảnh mã chậu…");
            try
            {
                var result = await app.Marker(id, false, lifetime.Token);
                if (!OwnsMarkerSheet(source, id, marker, generation, mock) || BlockRejectedMarkerSheet()) return;
                if (!result.Ok) { Text("MarkerSheetStatus", result.Error.Message); return; }
                markerTexture = MarkerPng.Decode(result.Value);
                if (!markerTexture) { Text("MarkerSheetStatus", "Ảnh mã chậu không hợp lệ. Hãy mở lại mã chậu."); return; }
                markerPng = result.Value;
                C<UnityEngine.UI.RawImage>("MarkerImage").texture = markerTexture;
                SetMarkerSaveButtons(true);
                Text("MarkerSheetStatus", "Sẵn sàng lưu mã " + marker + ".");
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (OwnsMarkerSheet(source, id, marker, generation, mock)) markerLoading = false;
            }
        }

        void ExportMarker(bool pdf)
        {
            var id = markerPlant;
            if (id == null || BlockRejectedMarkerSheet() || markerLoading || markerPng == null || !markerTexture) return;
            var source = store;
            var plant = source.Plant(id);
            var marker = plant?.MarkerId;
            bool mock = app.Config.useMock;
            int generation = markerGeneration;
            if (string.IsNullOrEmpty(marker) || !OwnsMarkerSheet(source, id, marker, generation, mock)) return;

            markerLoading = true;
            SetMarkerSaveButtons(false);
            Text("MarkerSheetTitle", plant.Name);
            Text("MarkerSheetStatus", "Đang chọn nơi lưu tệp…");
            void Complete(string message)
            {
                if (!OwnsMarkerSheet(source, id, marker, generation, mock) || BlockRejectedMarkerSheet()) return;
                markerLoading = false;
                SetMarkerSaveButtons(true);
                Text("MarkerSheetStatus", message);
            }
            try
            {
                // Compose from the same marker pixels that were accepted for the preview and tracker.
                var bytes = pdf ? MarkerPdf.Create(markerTexture, plant.Name, marker, mock) : markerPng;
                var exporter = app.GetComponent<MarkerExport>() ?? app.gameObject.AddComponent<MarkerExport>();
                exporter.Save(bytes, MarkerExport.FileName(marker, mock, pdf), Complete);
            }
            catch (MarkerPdf.UnsupportedCharacterException)
            {
                Complete(MarkerPdf.UnsupportedNameMessage);
            }
            catch (Exception error) when (error is System.IO.InvalidDataException || error is System.IO.IOException || error is ArgumentException)
            {
                Complete("Không tạo được tệp cho mã chậu này. Hãy kiểm tra tên cây hoặc thử lại.");
            }
        }
        MapPosition NextMapPosition()
        {
            var occupied = new HashSet<Vector2>(store.Plants.Where(p => p.Map != null).Select(p => new Vector2(p.Map.X, p.Map.Y)));
            var candidates = Enumerable.Range(0, 12).Select(i => new Vector2(.15f + i % 4 * .22f, .3f + i / 4 * .22f));
            int side = Mathf.CeilToInt(Mathf.Sqrt(occupied.Count + 1));
            var additional = Enumerable.Range(0, side * side)
                .Select(i => new Vector2((i % side + .5f) / side, (i / side + .5f) / side));
            var position = candidates.Concat(additional).First(p => !occupied.Contains(p));
            return new MapPosition { X = position.x, Y = position.y };
        }
        void ShowMapPage(int page)
        {
            if (mapPageCount == 0) return;
            mapPage = Mathf.Clamp(page, 0, mapPageCount - 1);
            for (int i = 0; i < mapPageCount; i++) Set("MapPage" + i, i == mapPage);
            Text("MapPageNumber", $"{mapPage + 1} / {mapPageCount}");
            C<UnityEngine.UI.Button>("MapPrevious").interactable = mapPage > 0;
            C<UnityEngine.UI.Button>("MapNext").interactable = mapPage + 1 < mapPageCount;
        }
        bool arrangingMap, editingMap;
        bool mapNeedsMeasurement;
        string movingPlant, mapScope;
        string[] mapSlots;
        string MapScope => "sg.v2.garden-layout." + (app && app.Config && !app.Config.useMock ? app.Config.apiBaseUrl.TrimEnd('/') : "mock") + "/";

        void RefreshMapLayout()
        {
            var host = C<RectTransform>("PlantRoster");
            RemoveGardenChild(C<RectTransform>("MapCard"));
            BuildMap(host, store.Plants.ToArray());
            Collect();
            LayoutGardenRoster();
            if (mapPageCount > 1) ShowMapPage(mapPage);
            Render();
        }

        void TapMapCell(int slot)
        {
            var id = mapSlots[slot];
            if (editingMap) { if (id != null) OpenPlantForm(id); return; }
            if (!arrangingMap) { if (id != null) Select(id); return; }
            if (movingPlant == null) movingPlant = id;
            else
            {
                int from = Array.IndexOf(mapSlots, movingPlant);
                if (from >= 0 && from != slot)
                {
                    mapSlots[from] = id;
                    mapSlots[slot] = movingPlant;
                    for (int i = 0; i < mapSlots.Length; i++)
                        if (mapSlots[i] != null) PlayerPrefs.SetInt(mapScope + mapSlots[i], i);
                    PlayerPrefs.Save();
                }
                movingPlant = null;
            }
            RefreshMapLayout();
        }

        void BuildMap(RectTransform host, PlantSummary[] plants)
        {
            mapPageCount = (plants.Length + MapPageSize - 1) / MapPageSize;
            if (mapPageCount == 0) return;
            // Keep valid placements from the previous eight-slot map, including its final partial page.
            int oldCapacity = (plants.Length + 7) / 8 * 8;
            foreach (var plant in plants)
            {
                int slot = PlayerPrefs.GetInt(mapScope + plant.Id, -1);
                if (slot >= 0 && slot < oldCapacity) mapPageCount = Mathf.Max(mapPageCount, slot / MapPageSize + 1);
            }
            var card = Box(host, "MapCard", 0, 0, 984, mapPageCount > 1 ? 620 : 480, Palette.Surface, 58);
            card.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.Glass, 58);
            mapSlots = new string[mapPageCount * MapPageSize];
            foreach (var plant in plants)
            {
                int saved = PlayerPrefs.GetInt(mapScope + plant.Id, -1);
                if (saved >= 0 && saved < mapSlots.Length && mapSlots[saved] == null) mapSlots[saved] = plant.Id;
            }
            var assigned = new HashSet<string>(mapSlots);
            for (int i = 0; i < plants.Length; i++)
            {
                var plant = plants[i];
                if (assigned.Contains(plant.Id)) continue;
                var pos = new Vector2(Mathf.Clamp01(plant.Map?.X ?? .5f), Mathf.Clamp01(plant.Map?.Y ?? .5f));
                int cell = Enumerable.Range(0, mapSlots.Length).Where(j => mapSlots[j] == null)
                    .OrderBy(j => Mathf.Abs(j / MapPageSize - i / MapPageSize))
                    .ThenBy(j => (pos - new Vector2(j % MapColumns / (float)(MapColumns - 1), j % MapPageSize / MapColumns)).sqrMagnitude).First();
                mapSlots[cell] = plant.Id;
            }
            if (movingPlant != null && !mapSlots.Contains(movingPlant)) movingPlant = null;
            string heading = editingMap ? "Chọn cây cần sửa" : !arrangingMap ? "Sơ đồ vườn" : movingPlant == null ? "Chọn cây cần dời" : "Chọn ô muốn đặt";
            Label(card, "MapSection", heading, 24, 12, 936, 68, 42, Palette.Ink, true);
            Button(card, "ArrangeMap", arrangingMap ? "Xong" : "Sắp xếp", 24, 86, 456, 144, Palette.Raised, Palette.Ink, 38)
                .GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => {
                    arrangingMap = !arrangingMap;
                    editingMap = false;
                    movingPlant = null;
                    RefreshMapLayout();
                });
            Button(card, "EditMapPlant", editingMap ? "Xong" : "Sửa cây", 504, 86, 456, 144, Palette.Raised, Palette.Ink, 38)
                .GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => {
                    editingMap = !editingMap;
                    arrangingMap = false;
                    movingPlant = null;
                    RefreshMapLayout();
                });
            mapNeedsMeasurement = true;
            var byId = plants.ToDictionary(p => p.Id);
            var map = Node(card, "GardenMap", 24, 186, 936, 308);
            for (int page = 0; page < mapPageCount; page++)
            {
                var layer = Node(map, "MapPage" + page, 0, 0, 936, 308);
                for (int cell = 0; cell < MapPageSize; cell++)
                {
                    int slot = page * MapPageSize + cell;
                    string id = mapSlots[slot];
                    string address = $"Hàng {slot / MapColumns + 1} · Cột {(char)('A' + cell % MapColumns)}";
                    if (id == null)
                    {
                        if (!arrangingMap)
                        {
                            var vacant = Node(layer, "Vacant" + slot, cell % MapColumns * MapColumnStep, cell / MapColumns * MapRowStep, MapPinWidth, 80);
                            Label(vacant, "VacantAddress" + slot, address + "\nÔ trống", 16, 10, 424, 100, 32, Palette.Muted);
                        }
                        else
                        {
                            var empty = Button(layer, "MapEmpty" + slot, address + "\nÔ trống", cell % MapColumns * MapColumnStep, cell / MapColumns * MapRowStep, MapPinWidth, MapPinHeight, Palette.Recessed, Palette.Muted, 32).GetComponent<UnityEngine.UI.Button>();
                            empty.interactable = movingPlant != null;
                            empty.onClick.AddListener(() => TapMapCell(slot));
                        }
                        continue;
                    }
                    var plant = byId[id];
                    var pin = Button(layer, "MapPlant" + id, "", cell % MapColumns * MapColumnStep, cell / MapColumns * MapRowStep, MapPinWidth, MapPinHeight, id == movingPlant ? Palette.Line : Palette.Raised, Palette.Ink);
                    pin.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.Glass, 30);
                    Label(pin, "MapAddress" + id, address, 16, 10, 424, 42, 30, Palette.Muted, true);
                    MapTextLine(pin, "MapName" + id, plant.Name, 55, 40, Palette.Ink, true);
                    var diagnosis = plant.LastDiagnosis;
                    bool suspected = diagnosis != null && !diagnosis.Uncertain && !string.IsNullOrWhiteSpace(diagnosis.Label) && diagnosis.Label != "tomato_healthy";
                    string status = suspected ? "Nghi bệnh: " + (string.IsNullOrWhiteSpace(diagnosis.LabelVi) ? diagnosis.Label : diagnosis.LabelVi)
                        : diagnosis?.Uncertain == true ? "Chưa rõ bệnh" : plant.Health?.DiseaseCapped == true ? "Có cảnh báo bệnh"
                        : HealthBadge.Label(plant.Health?.State);
                    MapTextLine(pin, "MapHealth" + id, status, 110, 35,
                        suspected || plant.Health?.DiseaseCapped == true ? Palette.Red : Palette.Ink, false);
                    Label(pin, "MapShape" + id, "?", 16, 160, 44, 42, 29, Palette.Green);
                    Label(pin, "MapSoil" + id, "—", 65, 160, 370, 42, 30, Palette.Muted);
                    ModelImage(pin, "V3Map" + id, 0, 0, 0, 0);
                    pin.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => TapMapCell(slot));
                }
            }
            if (mapPageCount > 1)
            {
                Button(card, "MapPrevious", "Trang trước", 24, 452, 292, 144, Palette.Line, Palette.Ink).GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => ShowMapPage(mapPage - 1));
                Label(card, "MapPageNumber", "", 332, 452, 320, 144, 30, Palette.Ink, alignment: TextAlignmentOptions.Center);
                Button(card, "MapNext", "Trang sau", 668, 452, 292, 144, Palette.Line, Palette.Ink).GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => ShowMapPage(mapPage + 1));
            }
        }
        void MapTextLine(RectTransform pin, string key, string value, float y, int size, Color color, bool bold)
        {
            var label = Label(pin, key, value, 16, y, MapPinWidth - 32, 60, size, color, bold);
            label.overflowMode = TextOverflowModes.Overflow;
        }

        float[] MeasureMapRows(float scale, int columns, float cellWidth, float touch)
        {
            var rowHeights = Enumerable.Repeat(touch, Mathf.CeilToInt(MapPageSize / (float)columns)).ToArray();
            for (int i = 0; i < mapSlots.Length; i++)
            {
                string id = mapSlots[i];
                int row = i % MapPageSize / columns;
                if (id == null)
                {
                    string empty = (arrangingMap ? "MapEmpty" + i + "Text" : "VacantAddress" + i);
                    rowHeights[row] = Mathf.Max(rowHeights[row], 14 + MeasureMapLabel(empty, 12, 10, cellWidth, scale));
                    continue;
                }
                float y = 10;
                y += MeasureMapLabel("MapAddress" + id, 12, y, cellWidth, scale);
                y += MeasureMapLabel("MapName" + id, 16, y, cellWidth, scale);
                y += MeasureMapLabel("MapHealth" + id, 13, y, cellWidth, scale);
                float metricHeight = MobileText(14) / scale * 1.6f;
                C<TMP_Text>("MapShape" + id).fontSize = MobileText(14) / scale;
                C<TMP_Text>("MapSoil" + id).fontSize = MobileText(14) / scale;
                Place(C<RectTransform>("MapShape" + id), 16, y, 44, metricHeight);
                Place(C<RectTransform>("MapSoil" + id), 65, y, cellWidth - 82, metricHeight);
                rowHeights[row] = Mathf.Max(rowHeights[row], y + metricHeight + 16);
            }
            return rowHeights;
        }

        float MeasureMapLabel(string name, float sp, float y, float cellWidth, float scale)
        {
            float width = cellWidth - 32;
            var text = C<TMP_Text>(name);
            text.fontSize = MobileText(sp) / scale;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            Place(text.rectTransform, 16, y, width, MapPinHeight * 8);
            text.rectTransform.ForceUpdateRectTransforms();
            text.ForceMeshUpdate(true, true);
            var info = text.textInfo;
            float rendered = info.lineCount == 0 ? 0 :
                info.lineInfo[0].ascender - info.lineInfo[info.lineCount - 1].descender;
            float naturalWidth = text.GetPreferredValues(text.text, Mathf.Infinity, Mathf.Infinity).x;
            float lines = Mathf.Max(1, info.lineCount, Mathf.Ceil(naturalWidth / (width * .94f)));
            float height = Mathf.Max(text.fontSize * 1.45f * lines, rendered + 8,
                text.GetPreferredValues(text.text, width, MapPinHeight * 8).y + 8);
            Place(text.rectTransform, 16, y, width, height);
            return height + 6;
        }

        bool featuredWithAttention, reconsiderFeaturedPlant;

        void RenderRoster()
        {
            var plants = store.Plants.ToArray();
            var priority = plants.FirstOrDefault(p => p.Health?.State == "critical") ??
                plants.FirstOrDefault(p => p.Health?.State == "warning");
            bool featuredExists = plants.Any(p => p.Id == FeaturedPlantId);
            // A cached healthy/empty roster must not suppress the first arriving priority.
            // After that promotion, keep card positions stable while the gardener stays here.
            bool initialPriority = !featuredWithAttention && priority != null &&
                UnityEngine.InputSystem.Pointer.current?.press.isPressed != true;
            bool featureChanged = false;
            if (!featuredExists || initialPriority || reconsiderFeaturedPlant)
            {
                string nextFeature = (priority ?? plants.FirstOrDefault())?.Id;
                featureChanged = nextFeature != FeaturedPlantId;
                FeaturedPlantId = nextFeature;
                featuredWithAttention = priority != null;
            }
            reconsiderFeaturedPlant = false;
            string signature = string.Join("|", plants.Select(p => $"{p.Id}:{p.Map?.X:R}:{p.Map?.Y:R}:{p.Name}:{p.Health?.State}:{p.Health?.DiseaseCapped}:{p.LastDiagnosis?.Label}:{p.LastDiagnosis?.LabelVi}:{p.LastDiagnosis?.Uncertain}"));
            if (mapScope != MapScope) { mapScope = MapScope; arrangingMap = editingMap = false; movingPlant = null; rosterSignature = null; }
            if (signature == rosterSignature)
            {
                if (featureChanged) LayoutGardenRoster();
                return;
            }
            rosterSignature = signature;
            var host = C<RectTransform>("PlantRoster");
            foreach (var child in host.Cast<Transform>().ToArray())
            {
                // Clear detached presentation immediately; Destroy is deferred to end-of-frame.
                foreach (var text in child.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (text.name.StartsWith("CardSoilplant-") || text.name.StartsWith("MapSoilplant-")) text.text = "—";
                    if (text.name.StartsWith("CardStatusplant-")) { text.text = HealthBadge.Label("unknown"); text.color = Palette.Muted; }
                    if (text.name.StartsWith("MapShapeplant-")) text.text = HealthBadge.Shape("unknown");
                }
                foreach (var water in child.GetComponentsInChildren<WateringEffect>(true)) water.SetWatering(false);
                foreach (var image in child.GetComponentsInChildren<UnityEngine.UI.RawImage>(true)) { image.texture = null; image.color = Color.clear; }
                RemoveGardenChild(child);
            }
            for (int i = 0; i < plants.Length; i++)
            {
                string id = plants[i].Id;
                var card = Button(host, "PlantCard" + id, "", 0, 0, 480, 632, Palette.Surface, Palette.Ink);
                Label(card, "CardName" + id, plants[i].Name, 24, 24, 432, 96, 34, Palette.Ink, true);
                var badge = Box(card, "CardBadge" + id, 24, 132, 432, 48, Palette.Recessed, 24);
                var badgeSurface = badge.GetComponent<SurfaceGraphic>();
                badgeSurface.SetFinish(SurfaceFinish.Glass, 24); badgeSurface.raycastTarget = false;
                Label(badge, "CardStatus" + id, "Thiếu dữ liệu", 12, 3, 408, 44, 24, Palette.Muted, true, TextAlignmentOptions.MidlineLeft);
                var display = Box(card, "CardDisplay" + id, 64, 192, 352, 302, Palette.Raised, 45).GetComponent<SurfaceGraphic>();
                display.raycastTarget = false;
                ModelImage(card, "V3Plant" + id, 64, 192, 352, 302);
                Icon(card, "PlantIcon" + id, 176, 278, 128, 128, IconKind.Leaf, Palette.Green);
                Label(card, "CardSoilLabel" + id, "Độ ẩm đất", 24, 514, 432, 40, 26, Palette.Muted);
                Label(card, "CardSoil" + id, "—", 24, 560, 360, 62, 40, Palette.Ink, true);
                Label(card, "CardAction" + id, "Xem cây", 0, 0, 1, 1, 38, Palette.Green, true);
                card.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(() => Select(id));
            }
            var empty = Box(host, "EmptyGardenCard", 0, 0, 984, 260, Palette.Surface, 55);
            empty.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.Glass, 55);
            empty.GetComponent<SurfaceGraphic>().raycastTarget = false;
            Icon(empty, "EmptyGardenIcon", 24, 24, 72, 72, IconKind.Garden, Palette.Green);
            Label(empty, "EmptyGarden", "", 0, 30, 984, 220, 36, Palette.Ink);
            empty.gameObject.SetActive(plants.Length == 0);
            BuildMap(host, plants);
            Collect();
            LayoutGardenRoster();
            if (mapPageCount > 1) ShowMapPage(mapPage); else mapPage = 0;
        }
        static void RemoveGardenChild(Transform child)
        {
            child.gameObject.SetActive(false);
            child.SetParent(null, false);
            if (Application.isPlaying) Destroy(child.gameObject);
            else DestroyImmediate(child.gameObject);
        }
    }
}
