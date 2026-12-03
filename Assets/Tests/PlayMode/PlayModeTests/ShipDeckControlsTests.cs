using System.Collections;
using ImagineQuest.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

public sealed class ShipDeckControlsTests
{
    private sealed class DeckFixture : IQuestArenaInteractable
    {
        public Transform InteractionTransform { get; }
        public string InteractionPrompt => "USE FIXTURE";
        public bool CanInteract => true;
        public int Uses { get; private set; }

        public DeckFixture(Transform target) => InteractionTransform = target;
        public void Interact() => Uses++;
    }

    [UnityTest]
    public IEnumerator BothMovementLayoutsWorkAndSpaceChoosesInteractionOrJump()
    {
        var previousSettings = InputSystem.settings;
        var testSettings = Object.Instantiate(previousSettings);
        testSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        testSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        bool wasRunningInBackground = Application.runInBackground;
        Application.runInBackground = true;
        InputSystem.settings = testSettings;
        var previousKeyboard = Keyboard.current;
        var keyboard = InputSystem.AddDevice<Keyboard>();
        var root = new GameObject("Ship controls test");
        var owner = new GameObject("Test ship owner");
        owner.transform.SetParent(root.transform);
        owner.SetActive(false);
        var ship = owner.AddComponent<CelestialClockQuestBootstrap>();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.SetParent(root.transform);
        floor.transform.position = new Vector3(1000f, 5.5f, 1000f);
        floor.transform.localScale = new Vector3(15f, 1f, 15f);
        var navigator = new GameObject("Test navigator");
        navigator.transform.SetParent(root.transform);
        navigator.transform.position = floor.transform.position + Vector3.up * .6f;
        var camera = new GameObject("Test camera").AddComponent<Camera>();
        var pivot = new GameObject("Test camera pivot").transform;
        pivot.SetParent(navigator.transform, false);
        camera.transform.SetParent(pivot, false);
        camera.enabled = false;
        var capsule = navigator.AddComponent<CharacterController>();
        capsule.height = 1.6f;
        capsule.radius = .25f;
        capsule.center = Vector3.up * .8f;
        var controller = navigator.AddComponent<CelestialClockPlayerController>();
        controller.Configure(ship, 2f, .1f);
        controller.SetInputEnabled(true);
        var target = new GameObject("Test fixture").transform;
        target.SetParent(root.transform);
        var fixture = new DeckFixture(target);
        Physics.SyncTransforms();

        try
        {
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(capsule.isGrounded);
            var start = navigator.transform.position;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.IsTrue(keyboard.rightArrowKey.isPressed, "The test keyboard must receive input in batch mode.");
            Assert.That(navigator.transform.position.x, Is.GreaterThan(start.x + .04f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(navigator.transform.position.z, Is.GreaterThan(start.z + .04f));
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return new WaitForSecondsRealtime(.3f);

            target.position = navigator.transform.position + new Vector3(0f, .68f, .8f);
            QuestArenaInteractionRegistry.Register(fixture);
            float deckHeight = navigator.transform.position.y;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(1, fixture.Uses);
            Assert.That(navigator.transform.position.y, Is.EqualTo(deckHeight).Within(.02f));

            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
            yield return new WaitForSecondsRealtime(.15f);
            Assert.AreEqual(2, fixture.Uses);

            target.position += Vector3.forward * 4f;
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return new WaitForSecondsRealtime(.13f);
            Assert.AreEqual(2, fixture.Uses);
            Assert.That(navigator.transform.position.y, Is.GreaterThan(deckHeight + .08f));
        }
        finally
        {
            QuestArenaInteractionRegistry.Unregister(fixture);
            InputSystem.RemoveDevice(keyboard);
            previousKeyboard?.MakeCurrent();
            InputSystem.settings = previousSettings;
            Application.runInBackground = wasRunningInBackground;
            Object.Destroy(testSettings);
            Object.Destroy(root);
        }
    }
}
