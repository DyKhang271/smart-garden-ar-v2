using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using TMPro;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        const float ShortReadabilityDensity = 3.375f;

        [UnityTest] public IEnumerator GardenReadabilityShowsReadingsAndKeepsRefreshSingleFlight()
        {
            var plant = ReadablePlant();
            var plants = new List<PlantSummary> { Plant(1), Plant(2), plant };
            store.ReplacePlants(plants);
            store.SetConnection(ConnectionMode.Mock);
            api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(plants));
            view.Select(plant.Id);
            ReadabilityShortProfile();
            yield return new WaitForSecondsRealtime(.4f);
            Canvas.ForceUpdateCanvases();

            var refresh = Node<Button>("Refresh");
            var target = ReadabilityScreenRect((RectTransform)refresh.transform);
            var face = ReadabilityScreenRect(Node<RectTransform>("RefreshVisual"));
            Assert.That(target.width / ShortReadabilityDensity, Is.EqualTo(48).Within(.05f));
            Assert.That(target.height / ShortReadabilityDensity, Is.EqualTo(48).Within(.05f));
            Assert.That(face.width / ShortReadabilityDensity, Is.EqualTo(30).Within(.05f));
            Assert.That(face.height / ShortReadabilityDensity, Is.EqualTo(30).Within(.05f));
            Assert.That(Node<TMP_Text>("RefreshText").gameObject.activeSelf, Is.False);
            AssertReadabilityDisplayed("UpdateAge", "DetailViewport");
            AssertReadabilityDisplayed("SoilValue", "DetailViewport");
            AssertReadabilityDisplayed("TemperatureValue", "DetailViewport");
            Assert.That(Node<TMP_Text>("UpdateAge").text, Does.StartWith("Cập nhật"));
            Assert.That(Node<TMP_Text>("SoilValue").text, Is.EqualTo("24%"));
            Assert.That(Node<TMP_Text>("TemperatureValue").text, Is.EqualTo("31.6°C"));
            Assert.That(ReadabilityScreenRect(Node<RectTransform>("TwinViewport")).height / ShortReadabilityDensity,
                Is.LessThan(115));

            var priorHierarchy = AssistiveSupport.activeHierarchy;
            var priorOverride = AssistiveSupport.screenReaderStatusOverride;
            var existing = new AccessibilityHierarchy();
            var existingNode = existing.AddNode("Nội dung hỗ trợ khác");
            try
            {
                AssistiveSupport.screenReaderStatusOverride = AssistiveSupport.ScreenReaderStatusOverride.ForceEnabled;
                AssistiveSupport.activeHierarchy = existing;
                Call(view, "UpdateRefreshAccessibility");
                Assert.That(AssistiveSupport.activeHierarchy, Is.SameAs(existing));
                var accessible = existing.rootNodes.Single(node => node.label == "Làm mới số đo");
                Assert.That(accessible.role, Is.EqualTo(AccessibilityRole.Button));
                Assert.That(accessible.frameGetter(), Is.EqualTo(accessible.frame));
                Assert.That(accessible.frame.width, Is.EqualTo(target.width).Within(.05f));

                var deferred = new TaskCompletionSource<ApiResult<List<PlantSummary>>>();
                api.NextPlants = deferred.Task;
                var edge = new Vector2(target.xMax - 4, target.center.y);
                Assert.That(edge.x, Is.GreaterThan(face.xMax), "Probe the real hit area outside the compact icon face.");
                ReadabilityClickAt("Refresh", edge);
                Assert.That(refresh.interactable, Is.False);
                Assert.That(Node<TMP_Text>("RefreshStatus").gameObject.activeInHierarchy, Is.True);
                Assert.That(Node<TMP_Text>("UpdateAge").text, Does.StartWith("Cập nhật"));
                Call(view, "UpdateRefreshAccessibility");
                Assert.That(accessible.state, Is.EqualTo(AccessibilityState.Disabled));
                Assert.That(accessible.value, Is.EqualTo("Đang làm mới"));

                var first = Field<System.Threading.CancellationTokenSource>(view, "detailLifetime");
                refresh.onClick.Invoke();
                Assert.That(Field<System.Threading.CancellationTokenSource>(view, "detailLifetime"), Is.SameAs(first));
                Assert.That(first.IsCancellationRequested, Is.False);
                deferred.SetResult(ApiResult<List<PlantSummary>>.Success(plants));
                var expiry = Time.realtimeSinceStartup + 5;
                while (!refresh.interactable)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(expiry));
                    yield return null;
                }
                Assert.That(Node<TMP_Text>("RefreshStatus").gameObject.activeInHierarchy, Is.False);
                view.Navigate("Garden");
                Call(view, "UpdateRefreshAccessibility");
                Assert.That(existing.rootNodes, Is.EquivalentTo(new[] { existingNode }));
            }
            finally
            {
                AssistiveSupport.activeHierarchy = priorHierarchy;
                AssistiveSupport.screenReaderStatusOverride = priorOverride;
            }
        }

        [UnityTest] public IEnumerator GardenReadabilityUncertainStopRemainsVisibleAndTargetsSelectedPlant()
        {
            var selected = ReadablePlant();
            selected.Latest.Time = DateTimeOffset.UtcNow.AddMinutes(-12);
            selected.Latest.ReceivedAt = selected.Latest.Time;
            selected.Latest.PumpOn = true;
            var other = Plant(1, "Cà chua ngoài sân");
            other.DeviceId = "other-stop-test-sensor";
            var plants = new List<PlantSummary> { other, Plant(2), selected };
            store.ReplacePlants(plants);
            store.SetConnection(ConnectionMode.Mock);
            api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(plants));
            view.Select(selected.Id);
            ReadabilityShortProfile();
            yield return new WaitForSecondsRealtime(.4f);

            Assert.That(Node<TMP_Text>("UpdateAge").text, Does.StartWith("Số đo cũ"));
            Assert.That(Node<TMP_Text>("SoilValue").text, Is.EqualTo("24%"));
            Assert.That(Node<Button>("PumpOn").interactable, Is.False);
            Assert.That(Node<Button>("PumpOn").gameObject.activeInHierarchy, Is.False);
            Assert.That(Node<TMP_Text>("PumpStatus").text, Does.Contain("Số đo cuối báo bơm đang tưới"));
            var stop = AssertDetailStopDock();

            var pending = new TaskCompletionSource<ApiResult<PumpAccepted>>();
            api.NextPump = pending.Task;
            api.NextCommand = Task.FromResult(ApiResult<CommandStatus>.Fail("TEST_NO_ACK", "Không phản hồi mô phỏng"));
            ReadabilityClickAt("PumpOff", stop.center);
            Assert.That(api.PumpRequests.Single().id, Is.EqualTo(selected.Id));
            Assert.That(api.PumpRequests.Single().action, Is.EqualTo("off"));
            Assert.That(Node<Button>("PumpOff").interactable, Is.False);
            Assert.That(Node<TMP_Text>("PumpStatus").text, Does.Contain("Đang gửi lệnh dừng"));
            var scroll = Node<ScrollRect>("Detail");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            Assert.That(scroll.content.anchoredPosition.y, Is.GreaterThan(0));
            var scrolledStop = AssertDetailStopDock();
            Assert.That(scrolledStop.yMin, Is.EqualTo(stop.yMin).Within(.2f));
            ReadabilityClickAt("PumpOff", scrolledStop.center);
            Assert.That(api.PumpRequests, Has.Count.EqualTo(1), "Repeated taps while OFF is pending send no second request.");

            const string commandId = "stop-dock-test-off";
            var binding = PumpBinding.From(selected);
            pending.SetResult(ApiResult<PumpAccepted>.Success(new PumpAccepted { CommandId = commandId, Binding = binding }));
            yield return null;
            Assert.That(store.AwaitingStop(selected.Id), Is.True);
            Assert.That(Node<TMP_Text>("PumpStatus").text, Does.Contain("đang chờ xác nhận"));
            float awaitingHeight = ReadabilityScreenRect(Node<RectTransform>("PumpStopDock")).height;
            var timeout = Json.Clone(store.LastCommand(selected.Id));
            timeout.Status = "timeout";
            store.Apply(timeout);
            yield return null;
            Assert.That(Node<TMP_Text>("PumpStatus").text, Does.Contain("Chưa xác nhận bơm đã tắt").And.Contain("Không tự gửi lại"));
            Assert.That(ReadabilityScreenRect(Node<RectTransform>("PumpStopDock")).height, Is.GreaterThan(awaitingHeight),
                "Long unconfirmed status must reserve more space for the same active dock.");
            scrolledStop = AssertDetailStopDock();
            Assert.That(scrolledStop.yMin, Is.EqualTo(stop.yMin).Within(.2f));
            Assert.That(api.PumpRequests, Has.Count.EqualTo(1), "Uncertainty does not send a command automatically.");

            var manual = new TaskCompletionSource<ApiResult<PumpAccepted>>();
            api.NextPump = manual.Task;
            ReadabilityClickAt("PumpOff", scrolledStop.center);
            Assert.That(api.PumpRequests, Has.Count.EqualTo(2));
            Assert.That(api.PumpRequests.Last().id, Is.EqualTo(selected.Id));
            api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(plants));
            view.Select(other.Id);
            yield return null;
            Assert.That(view.SelectedPlant, Is.EqualTo(other.Id));
            Assert.That(Node<RectTransform>("PumpStopDock").gameObject.activeInHierarchy, Is.False);
            manual.SetResult(ApiResult<PumpAccepted>.Fail("TEST_OFF_ONLY", "Lệnh dừng giả lập"));
            yield return null;
            Assert.That(Node<RectTransform>("PumpStopDock").gameObject.activeInHierarchy, Is.False);
            Assert.That(api.PumpRequests.All(request => request.id == selected.Id && request.action == "off"), Is.True);
        }

        Rect AssertDetailStopDock()
        {
            var dock = Node<RectTransform>("PumpStopDock");
            var button = Node<RectTransform>("PumpOff");
            Assert.That(button.parent, Is.EqualTo(dock));
            AssertReadabilityDisplayed("PumpOff", "PumpStopDock");
            AssertReadabilityDisplayed("PumpStatus", "PumpStopDock");
            var stop = ReadabilityScreenRect(button);
            var lane = ReadabilityScreenRect(dock);
            var viewport = ReadabilityScreenRect(Node<RectTransform>("DetailViewport"));
            var navigation = ReadabilityScreenRect(Node<RectTransform>("Navigation"));
            Assert.That(stop.height / ShortReadabilityDensity, Is.GreaterThanOrEqualTo(47.99f));
            Assert.That(stop.width / lane.width, Is.GreaterThan(.9f));
            Assert.That(viewport.yMin, Is.GreaterThanOrEqualTo(lane.yMax - .2f));
            Assert.That(lane.yMin, Is.GreaterThanOrEqualTo(navigation.yMax - .2f));
            return stop;
        }

        [UnityTest] public IEnumerator DetailWateringCardFollowsPreviewAndAllReadingsAndKeepsConfirmation()
        {
            var selected = ReadablePlant();
            selected.Latest.Humidity = 58;
            selected.Latest.Light = 8320;
            var plants = new List<PlantSummary> { Plant(1), Plant(2), selected };
            store.ReplacePlants(plants);
            store.SetConnection(ConnectionMode.Mock);
            api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(plants));
            view.Select(selected.Id);
            ReadabilityShortProfile();
            yield return new WaitForSecondsRealtime(.4f);

            var viewport = ReadabilityScreenRect(Node<RectTransform>("DetailViewport"));
            var tree = ReadabilityScreenRect(Node<RectTransform>("TwinViewport"));
            Assert.That(Mathf.Min(tree.yMax, viewport.yMax) - Mathf.Max(tree.yMin, viewport.yMin),
                Is.GreaterThan(24 * ShortReadabilityDensity), "The tree is visible on entry at 320 dp and 130% text.");
            var card = Node<RectTransform>("PumpCard");
            var cardAtEntry = ReadabilityScreenRect(card);
            foreach (var name in new[] { "PlantHero", "SoilCard", "TemperatureCard", "HumidityCard", "LightCard" })
            {
                Assert.That(ReadabilityScreenRect(Node<RectTransform>(name)).yMin,
                    Is.GreaterThan(cardAtEntry.yMax), name + " is above watering");
            }
            float gap = (ReadabilityScreenRect(Node<RectTransform>("LightCard")).yMin - cardAtEntry.yMax) / ShortReadabilityDensity;
            Assert.That(gap, Is.EqualTo(8).Within(.1f));
            Assert.That(Node<TMP_Text>("HumidityValue").text, Is.EqualTo("58%"));
            Assert.That(Node<TMP_Text>("LightValue").text, Is.EqualTo("8,320 lux"));
            Assert.That(Node<TMP_Text>("PumpStatus").gameObject.activeSelf, Is.False, "Idle guidance is conveyed by the duration and controls.");

            var scroll = Node<ScrollRect>("Detail");
            var top = scroll.viewport.InverseTransformPoint(card.TransformPoint(new Vector2(0, card.rect.yMax))).y;
            scroll.content.anchoredPosition += Vector2.up * (scroll.viewport.rect.yMax - top - 24);
            yield return null;
            AssertReadabilityDisplayed("PumpCard", "DetailViewport");
            foreach (var name in new[] { "PumpOn", "PumpOff", "DurationSlider" })
            {
                var control = ReadabilityScreenRect(Node<RectTransform>(name));
                Assert.That(control.height / ShortReadabilityDensity, Is.GreaterThanOrEqualTo(47.99f), name);
                Assert.That(control.width / ShortReadabilityDensity, Is.GreaterThanOrEqualTo(47.99f), name);
            }
            ReadabilityClickAt("PumpOn", ReadabilityScreenRect(Node<RectTransform>("PumpOn")).center);
            var modal = Node<RectTransform>("Modal");
            Assert.That(modal.gameObject.activeInHierarchy, Is.True);
            Assert.That(api.PumpRequests, Is.Empty, "Start opens the confirmation before sending anything.");

            store.Plant(selected.Id).Latest.PumpOn = true;
            Call(view, "Render");
            yield return null;
            Canvas.ForceUpdateCanvases();
            var stop = AssertDetailStopDock();
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = new Vector2(stop.xMin + 6 * ShortReadabilityDensity, stop.center.y),
                button = PointerEventData.InputButton.Left
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject.transform.IsChildOf(modal), Is.True,
                "The dialog scrim blocks taps through to the urgent Stop.");
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.That(api.PumpRequests, Is.Empty, "Tapping over Stop behind the confirmation sends no command.");

            ReadabilityClickAt("ModalCancel", ReadabilityScreenRect(Node<RectTransform>("ModalCancel")).center);
            Assert.That(api.PumpRequests, Is.Empty);
            yield return null;
            Canvas.ForceUpdateCanvases();
            pointer.position = AssertDetailStopDock().center;
            hits.Clear();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                Is.SameAs(Node<Button>("PumpOff").gameObject), "Closing the modal restores the topmost Stop target.");
        }

        [UnityTest] public IEnumerator GardenReadabilitySizesPriorityAndSecondaryCardsWithoutChangingTouchIdentity()
        {
            var selected = ReadablePlant();
            var plants = new List<PlantSummary> { Plant(1, "Cà chua ngoài sân"), Plant(2), selected, Plant(4) };
            view.Navigate("Garden");
            ReadabilityShortProfile();
            Assert.That(Node<RectTransform>("PlantCardplant-01").anchoredPosition.y, Is.EqualTo(0).Within(.01f),
                "Begin with a cached healthy or undecided roster before the first accepted readings.");
            var accepted = new TaskCompletionSource<ApiResult<List<PlantSummary>>>();
            api.NextPlants = accepted.Task;
            var refresh = app.Refresh(System.Threading.CancellationToken.None);
            accepted.SetResult(ApiResult<List<PlantSummary>>.Success(plants));
            yield return Await(refresh);
            yield return new WaitForSecondsRealtime(.4f);

            var viewport = Node<RectTransform>("GardenViewport");
            var roster = Node<RectTransform>("PlantRoster");
            var hero = Node<RectTransform>("PlantCard" + selected.Id);
            var other = Node<RectTransform>("PlantCardplant-01");
            Assert.That(hero.anchoredPosition.y, Is.EqualTo(0).Within(.01f));
            Assert.That(other.rect.height, Is.LessThan(hero.rect.height));
            Assert.That(other.rect.width, Is.EqualTo(roster.rect.width).Within(.01f));
            Assert.That(ReadabilityScreenRect(Node<RectTransform>("V3Plantplant-01")).width / ShortReadabilityDensity, Is.LessThan(40));
            AssertReadabilityDisplayed("CardAction" + selected.Id, viewport.name);
            ReadabilityClickAt(hero.name, ReadabilityScreenRect(Node<RectTransform>("CardAction" + selected.Id)).center);
            Assert.That(view.SelectedPlant, Is.EqualTo(selected.Id));
            Assert.That(view.CurrentPage, Is.EqualTo("Detail"));
            yield return null;
        }

        PlantSummary ReadablePlant()
        {
            var plant = Plant(3, "Cà chua ban công");
            plant.DeviceId = "readability-sensor";
            plant.DeviceOnline = true;
            var time = DateTimeOffset.UtcNow.AddSeconds(-5);
            plant.Latest = new Latest { Time = time, ReceivedAt = time, Soil = 24, Temperature = 31.6f };
            plant.Health = new Health { Value = .32f, State = "critical" };
            return plant;
        }

        void ReadabilityShortProfile()
        {
            MobileProfile(1080, 1600);
            Set(view, "previewWidthDp", 320f);
            Set(view, "previewFontScale", 1.3f);
            var safe = Node<RectTransform>("SafeArea");
            safe.anchorMin = new Vector2(0, 16 * ShortReadabilityDensity / 1600);
            safe.anchorMax = new Vector2(1, 1 - 24 * ShortReadabilityDensity / 1600);
            Canvas.ForceUpdateCanvases();
            Call(view, "RefreshMobileLayout");
            Call(view, "FinishPageMotion");
            Canvas.ForceUpdateCanvases();
        }

        Rect ReadabilityScreenRect(RectTransform target)
        {
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            var a = mobileCamera.WorldToScreenPoint(corners[0]);
            var b = mobileCamera.WorldToScreenPoint(corners[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        void AssertReadabilityDisplayed(string name, string viewport)
        {
            var item = Node<RectTransform>(name);
            var rect = ReadabilityScreenRect(item);
            var clip = ReadabilityScreenRect(Node<RectTransform>(viewport));
            Assert.That(item.gameObject.activeInHierarchy, Is.True, name);
            Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(clip.xMin - .2f), name);
            Assert.That(rect.xMax, Is.LessThanOrEqualTo(clip.xMax + .2f), name);
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(clip.yMin - .2f), name);
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(clip.yMax + .2f), name);
            if (!item.TryGetComponent<TMP_Text>(out var text)) return;
            text.ForceMeshUpdate();
            Assert.That(text.isTextOverflowing, Is.False, name);
        }

        void ReadabilityClickAt(string name, Vector2 point)
        {
            var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject),
                Is.SameAs(Node<Button>(name).gameObject), string.Join(" > ", hits.Select(hit => hit.gameObject.name)));
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
    }
}
