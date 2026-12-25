"""Names of every prop under the art pipeline rules (D:\\ClaudeData\\ART_RULES.md): Category_Theme_NN.
Left: the key used by the modelling scripts and the map builders. Right: the object, its GLB file and, by its first word,
its folder: Assets/Models/<Category>/<Category_Theme_NN>.glb"""
NAMES = {
    # medical
    "DentalChair": "Chair_Dental_01", "ExamTable": "Table_Exam_01", "ChiroTable": "Table_Chiro_01", "SurgeryTable": "Table_Surgery_01",
    "SurgeryLamp": "Lamp_Surgery_01", "IVStand": "Stand_Medical_01", "HospitalBed": "Bed_Hospital_01", "MedCabinet": "Cabinet_Medical_01",
    "SinkCounter": "Sink_Medical_01", "XrayScreen": "Screen_Xray_01", "Skeleton": "Display_Skeleton_01", "BigTooth": "Display_Tooth_01",
    "EyeChart": "Sign_Eyechart_01", "Braces": "Sign_Braces_01", "ScreenDivider": "Screen_Divider_01",
    # office
    "Desk": "Desk_Office_01", "OfficeChair": "Chair_Office_01", "WaitingChairs": "Chair_Waiting_01", "Sofa": "Sofa_Office_01",
    "CoffeeTable": "Table_Coffee_01", "Bookshelf": "Shelf_Books_01", "FilingCabinet": "Cabinet_Filing_01", "Reception": "Counter_Reception_01",
    "Plant": "Plant_Office_01", "Whiteboard": "Board_Office_01", "ConferenceTable": "Table_Conference_01", "Painting_A": "Picture_Painting_01",
    "Painting_B": "Picture_Painting_02", "Painting_C": "Picture_Painting_03", "Diploma": "Picture_Diploma_01", "Toilet": "Toilet_Bathroom_01",
    "BathSink": "Sink_Bathroom_01", "WaterCooler": "Cooler_Office_01", "JusticeScales": "Display_Justice_01", "StorageShelf": "Shelf_Storage_01",
    "BoxStack": "Box_Storage_01", "Lockers": "Locker_Office_01", "ToyTable": "Table_Toy_01",
    # outdoor
    "Car_Red": "Car_Street_01", "Car_Blue": "Car_Street_02", "Car_White": "Car_Street_03", "Car_Taxi": "Car_Taxi_01", "Ambulance": "Car_Ambulance_01",
    "Tank": "Tank_Army_01", "Fountain": "Fountain_Plaza_01", "FountainWater": "Fountain_Water_01", "Potty": "Toilet_Portable_01",
    "Bench": "Bench_Plaza_01", "LampPost": "Lamp_Plaza_01", "Tree": "Tree_Plaza_01", "Hedge": "Plant_Hedge_01", "Planter": "Plant_Planter_01",
    "ParkingStop": "Barrier_Parking_01",
    # street, park and bank
    "Dumpster": "Bin_Dumpster_01", "TrashCan": "Bin_Trash_01", "RecycleBin": "Bin_Recycle_01", "Litter_Can": "Litter_Can_01",
    "Litter_Paper": "Litter_Paper_01", "Litter_Bottle": "Litter_Bottle_01", "Litter_Bag": "Litter_Bag_01", "Litter_Cup": "Litter_Cup_01",
    "Litter_News": "Litter_News_01", "Litter_Pizza": "Litter_Pizza_01", "StopSign": "Sign_Stop_01", "StreetSign": "Sign_Street_01",
    "TrafficLight": "Lamp_Traffic_01", "StreetLight": "Lamp_Street_01", "FireHydrant": "Hydrant_Street_01", "Mailbox": "Mailbox_Street_01",
    "Bollard": "Barrier_Bollard_01", "TrafficCone": "Barrier_Cone_01", "RoadBarrier": "Barrier_Road_01", "Manhole": "Manhole_Street_01",
    "BusStop": "Shelter_Bus_01", "PicnicTable": "Table_Picnic_01", "NewsBox": "Stand_News_01", "BikeRack": "Stand_Bike_01",
    "PayStation": "Machine_Parking_01", "ParkingMeter": "Machine_Meter_01", "BoomGate": "Barrier_Boom_01", "Gazebo": "Shelter_Gazebo_01",
    "Slide": "Playground_Slide_01", "Swings": "Playground_Swings_01", "SpringRider": "Playground_Rider_01", "SandToys": "Playground_Sand_01",
    "Statue": "Statue_Park_01", "Rock": "Rock_Park_01", "RockSmall": "Rock_Park_02", "Reeds": "Plant_Reeds_01", "LilyPad": "Plant_Lily_01",
    "Duck": "Animal_Duck_01", "FootBridge": "Bridge_Park_01", "Bush": "Plant_Bush_01", "PineTree": "Tree_Pine_01", "TreeBig": "Tree_Park_01",
    "TreeAutumn": "Tree_Autumn_01", "FenceIron": "Fence_Iron_01", "FencePicket": "Fence_Picket_01", "FenceWood": "Fence_Wood_01",
    "GateIron": "Gate_Iron_01", "GatePicket": "Gate_Picket_01", "GateWood": "Gate_Wood_01", "BankCounter": "Counter_Bank_01", "ATM": "Machine_Cash_01",
    "VaultDoor": "Door_Vault_01", "SafeDeposit": "Cabinet_Deposit_01", "GoldBars": "Money_Gold_01", "CashCart": "Money_Cart_01",
    "Stanchion": "Barrier_Rope_01", "Flagpole": "Flag_Bank_01", "Safe": "Safe_Bank_01"}
MATERIAL = "Palette_{set}_A"        # embedded in the GLB: the shared colour palette, one material per object


def collision_name(name):           # Table_Exam_01 -> TableCollision_Exam_01: the low-poly shape the game collides with
    category, rest = name.split("_", 1); return f"{category}Collision_{rest}"
