(() => {
    "use strict";

    const root = document.getElementById("pallet-visualizer");
    if (!root) return;

    const canvas = document.getElementById("pallet-visualizer-canvas");
    const stage = document.getElementById("pallet-visualizer-stage");
    const selector = document.getElementById("pallet-visualizer-select");
    const list = document.getElementById("pallet-visualizer-elements");
    const manualNotice = document.getElementById("pallet-manual-visual-notice");
    const error = document.getElementById("pallet-visualizer-error");
    const selectionText = document.getElementById("pallet-visualizer-selection");
    const data = JSON.parse(root.dataset.palletData || "[]");
    const automaticPallets = data.filter(pallet => !pallet.RequiresManualPlacement);
    const elementColors = new Map();
    const distinctColors = [
        "#1d4ed8", "#15803d", "#b45309", "#7e22ce", "#be123c", "#0f766e",
        "#4d7c0f", "#c026d3", "#c2410c", "#4338ca", "#047857", "#b91c1c"
    ];
    data.flatMap(pallet => pallet.Elements).forEach(element => {
        if (!elementColors.has(element.ElementId)) {
            elementColors.set(element.ElementId, distinctColors[elementColors.size % distinctColors.length]);
        }
    });

    data.forEach((pallet, index) => {
        const option = document.createElement("option");
        option.value = String(index);
        option.textContent = pallet.RequiresManualPlacement
            ? `Manuel anbefaling · ${pallet.PalletDefinitionName}`
            : `Palle ${pallet.SequenceNumber} · ${pallet.PalletDefinitionName}`;
        selector.append(option);
    });

    if (automaticPallets.length === 0) {
        canvas.remove();
        stage.remove();
        document.getElementById("pallet-view-reset").disabled = true;
    }

    if (!window.BABYLON && automaticPallets.length > 0) {
        showError("3D-visningen kunne ikke indlæses. Kontrollér internetforbindelsen; placeringsinstruktionerne nedenfor kan stadig bruges.");
    }

    let engine = null;
    let scene = null;
    let camera = null;
    let currentMeshes = [];
    let currentMaterials = [];
    let activePallet = null;
    let selectedElementId = null;

    if (window.BABYLON && automaticPallets.length > 0) {
        try {
            // Keep the wheel event available to Babylon for zooming, but cancel the browser's page scroll.
            canvas.addEventListener("wheel", event => event.preventDefault(), { passive: false });
            engine = new BABYLON.Engine(canvas, true, { preserveDrawingBuffer: true, stencil: true });
            scene = new BABYLON.Scene(engine);
            scene.clearColor = new BABYLON.Color4(0, 0, 0, 0);

            camera = new BABYLON.ArcRotateCamera("pallet-camera", -Math.PI / 3, 1.08, 6, BABYLON.Vector3.Zero(), scene);
            camera.attachControl(canvas, true);
            camera.lowerBetaLimit = 0.18;
            camera.upperBetaLimit = Math.PI / 2.05;
            camera.inertia = 0;
            camera.panningInertia = 0;
            camera.angularSensibilityX = 300;
            camera.angularSensibilityY = 300;
            camera.wheelPrecision = 5;
            camera.panningSensibility = 75;
            canvas.addEventListener("contextmenu", event => event.preventDefault());
            new BABYLON.HemisphericLight("ambient-light", new BABYLON.Vector3(0, 1, 0), scene).intensity = 0.9;
            const keyLight = new BABYLON.DirectionalLight("key-light", new BABYLON.Vector3(-1, -2, -1), scene);
            keyLight.intensity = 0.45;

            engine.runRenderLoop(() => scene.render());
            window.addEventListener("resize", () => engine.resize());
            scene.onPointerObservable.add(pointerInfo => {
                if (pointerInfo.type !== BABYLON.PointerEventTypes.POINTERPICK || !pointerInfo.pickInfo?.hit) return;
                const elementId = pointerInfo.pickInfo.pickedMesh?.metadata?.elementId;
                if (elementId) selectElement(elementId);
            });
        } catch {
            engine?.dispose();
            engine = null;
            scene = null;
            showError("3D-visningen kunne ikke startes i denne browser. Placeringsinstruktionerne nedenfor kan stadig bruges.");
        }
    }

    selector.addEventListener("change", () => renderSelectedPallet());
    document.getElementById("pallet-previous").addEventListener("click", () => moveSelection(-1));
    document.getElementById("pallet-next").addEventListener("click", () => moveSelection(1));
    document.getElementById("pallet-view-reset").addEventListener("click", () => {
        if (activePallet) frameCamera(activePallet);
    });

    list.addEventListener("click", event => {
        const button = event.target.closest("[data-element-id]");
        if (button) selectElement(button.dataset.elementId);
    });

    document.querySelectorAll("[data-packing-element-id]").forEach(element => {
        element.addEventListener("click", () => {
            const id = element.dataset.packingElementId;
            const palletIndex = data.findIndex(pallet => pallet.Elements.some(item => item.ElementId === id));
            if (palletIndex >= 0) {
                selector.value = String(palletIndex);
                renderSelectedPallet();
                selectElement(id);
            }
        });
        element.classList.add("pallet-element-link");
        element.style.color = colorForId(element.dataset.packingElementId);
        element.setAttribute("role", "button");
        element.setAttribute("tabindex", "0");
        element.setAttribute("title", "Vis elementet i 3D-modellen");
        element.addEventListener("keydown", event => {
            if (event.key === "Enter" || event.key === " ") {
                event.preventDefault();
                element.click();
            }
        });
    });

    renderSelectedPallet();

    function renderSelectedPallet() {
        const pallet = data[Number(selector.value)] || data[0];
        if (!pallet) return;
        activePallet = pallet;
        selectedElementId = null;
        list.replaceChildren();
        selectionText.textContent = "Vælg et element for at se dets mål.";
        manualNotice.classList.toggle("d-none", !pallet.RequiresManualPlacement);
        stage.classList.toggle("d-none", pallet.RequiresManualPlacement || !window.BABYLON || !engine);
        list.classList.toggle("d-none", pallet.RequiresManualPlacement);

        if (pallet.RequiresManualPlacement) {
            disposePalletMeshes();
            pallet.ManualElementIds.forEach(id => {
                const item = document.createElement("div");
                item.className = "list-group-item";
                item.textContent = id;
                list.append(item);
            });
            return;
        }

        if (!engine || !scene) return;
        drawPallet(pallet);
        pallet.Elements.forEach(element => {
            const item = document.createElement("button");
            item.type = "button";
            item.className = "list-group-item list-group-item-action text-start pallet-visualizer-element";
            item.dataset.elementId = element.ElementId;
            const label = document.createElement("strong");
            label.textContent = element.ElementId;
            label.style.color = colorForId(element.ElementId);
            const detail = document.createElement("span");
            detail.className = "ms-2 text-body-secondary";
            detail.textContent = `${element.LengthMm} × ${element.WidthMm} × ${element.HeightMm} mm · ${element.Orientation}`;
            item.append(label, detail);
            list.append(item);
        });
    }

    function drawPallet(pallet) {
        disposePalletMeshes();
        const mm = value => value / 1000;
        const length = Math.max(0.1, mm(pallet.PalletLengthMm));
        const width = Math.max(0.1, mm(pallet.PalletWidthMm));
        const deckHeight = Math.max(0.02, mm(pallet.PalletDeckHeightMm));
        const deck = BABYLON.MeshBuilder.CreateBox("pallet-deck", {
            width: length, height: deckHeight, depth: width
        }, scene);
        deck.position.set(length / 2, deckHeight / 2, width / 2);
        const deckMaterial = makeMaterial("pallet-material", "#9b6b3f");
        deck.material = deckMaterial;
        currentMeshes.push(deck);
        currentMaterials.push(deckMaterial);

        pallet.Elements.forEach((element, index) => {
            const mesh = BABYLON.MeshBuilder.CreateBox(`element-${index}`, {
                width: mm(element.LengthMm),
                height: mm(element.HeightMm),
                depth: mm(element.WidthMm)
            }, scene);
            mesh.position.set(
                mm(element.Xmm + element.LengthMm / 2),
                mm(element.Ymm + element.HeightMm / 2),
                mm(element.Zmm + element.WidthMm / 2));
            mesh.metadata = { elementId: element.ElementId };
            const material = makeMaterial(`element-material-${index}`, colorForId(element.ElementId));
            mesh.material = material;
            currentMeshes.push(mesh);
            currentMaterials.push(material);
        });

        frameCamera(pallet);
    }

    function makeMaterial(name, hex) {
        const material = new BABYLON.StandardMaterial(name, scene);
        material.diffuseColor = BABYLON.Color3.FromHexString(hex);
        material.specularColor = new BABYLON.Color3(0.15, 0.15, 0.15);
        return material;
    }

    function frameCamera(pallet) {
        const length = pallet.PalletLengthMm / 1000;
        const width = pallet.PalletWidthMm / 1000;
        const height = Math.max(pallet.TotalHeightMm, pallet.PalletDeckHeightMm) / 1000;
        camera.setTarget(new BABYLON.Vector3(length / 2, height / 2, width / 2));
        camera.radius = Math.max(length, width, height) * 2.6;
        camera.lowerRadiusLimit = Math.max(1, camera.radius * 0.2);
        camera.upperRadiusLimit = camera.radius * 4;
        camera.alpha = -Math.PI / 3;
        camera.beta = 1.08;
    }

    function selectElement(elementId) {
        selectedElementId = elementId;
        document.querySelectorAll(".pallet-visualizer-element").forEach(item => {
            const selected = item.dataset.elementId === elementId;
            item.classList.toggle("is-selected", selected);
        });
        currentMeshes.forEach(mesh => {
            if (!mesh.metadata?.elementId) return;
            const material = mesh.material;
            material.emissiveColor = mesh.metadata.elementId === selectedElementId
                ? new BABYLON.Color3(0.22, 0.18, 0.02)
                : BABYLON.Color3.Black();
        });
        const element = activePallet?.Elements.find(item => item.ElementId === elementId);
        selectionText.textContent = element
            ? `${element.ElementId}: ${element.LengthMm} × ${element.WidthMm} × ${element.HeightMm} mm. ${element.Orientation}.`
            : "Vælg et element for at se dets mål.";
    }

    function disposePalletMeshes() {
        currentMeshes.forEach(mesh => mesh.dispose());
        currentMaterials.forEach(material => material.dispose());
        currentMeshes = [];
        currentMaterials = [];
    }

    function moveSelection(offset) {
        const next = (Number(selector.value) + offset + data.length) % data.length;
        selector.value = String(next);
        renderSelectedPallet();
    }

    function colorForId(elementId) {
        return elementColors.get(elementId) || distinctColors[0];
    }

    function showError(message) {
        error.textContent = message;
        error.classList.remove("d-none");
    }
})();
