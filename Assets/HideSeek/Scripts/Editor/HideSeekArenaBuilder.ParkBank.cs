using System.Collections.Generic;
using UnityEngine;

namespace Game.HideSeek.EditorTools
{
    /// <summary>
    /// Spiral Park's bank: the V-shaped building from the sketch, turned 40 degrees to follow the avenue. Lobby with
    /// tellers, loans and manager's offices (a hidden strip behind the manager's wall), staff room, vault behind a steel
    /// gate with a hatch to the basement, and a tunnel under the street to the pump house in the park.
    /// Built square-on in a <see cref="Frame"/> (local x along the front, local z towards the avenue), then turned.
    /// </summary>
    public static partial class HideSeekArenaBuilder
    {
        private const float BankYaw = -40f;                                   // local +X faces north-east
        private static readonly Vector3 BankCorner = new Vector3(-11.25f, 0f, -4.3f);  // the V's point, local (0, 0)
        private const float BankTop = 0.02f, BankHeight = 3.98f;

        /// <summary>Builds the bank and pump house; returns the holes the map's ground needs under their hatches.</summary>
        private static List<Rect> BuildBank(Transform map, ParkMaterials m)
        {
            var f = new Frame(map, "Bank", new Vector3(1000f, 0f, 1000f));
            var root = f.Root;

            GameObject B(string n, float x0, float x1, float z0, float z1, float y0, float y1, Material mat)
                => Block(root, n, f.X(x0), f.X(x1), f.Z(z0), f.Z(z1), y0, y1, mat);
            void P(string n, float x0, float x1, float z0, float z1, float top, Material mat)
                => Paint(root, n, f.X(x0), f.X(x1), f.Z(z0), f.Z(z1), top, mat);
            Hole[] Shift(float by, params Hole[] holes)
            {
                var list = new Hole[holes.Length];
                for (int i = 0; i < holes.Length; i++) { list[i] = holes[i]; list[i].At += by; }
                return list;
            }
            // Walls: along local X at z, or along local Z at x. Holes are given in local coordinates.
            void WallX(string n, float z, float x0, float x1, float t, Material mat, float height, params Hole[] holes)
                => Wall(root, n, false, f.Z(z), f.X(x0), f.X(x1), BankTop, t, mat, Shift(f.Offset.x, holes), doorPrefix: "Bank", height: height);
            void WallZ(string n, float x, float z0, float z1, float t, Material mat, float height, params Hole[] holes)
                => Wall(root, n, true, f.X(x), f.Z(z0), f.Z(z1), BankTop, t, mat, Shift(f.Offset.z, holes), doorPrefix: "Bank", height: height);
            GameObject Item(string prop, float x, float z, float yaw, float y = BankTop) => Prop(root, prop, f.P(x, z, y), yaw);
            void Spot(string n, float x, float z, bool secret, float y = BankTop) => HidingSpotAt(root, n, f.P(x, z, y), secret);
            void Lamp(string n, float x, float z, float y, float range) => PointLight(root, n, f.P(x, z, y), range, 1.4f, new Color(1f, 0.95f, 0.85f));

            // ---------------------------------------------------------- floor and hatch
            // The player's box stays square to the map while these stairs are turned 40 degrees, so its corners reach
            // further: the openings run 0.5 m past the bottom step and 0.2 m past the top one, or heads catch the slab.
            var vaultHatch = f.R(-4.4f, -3.0f, -15.9f, -12.9f);
            var vaultSteps = f.R(-4.4f, -3.0f, -15.9f, -13.1f);
            var pumpHatch = f.R(21.3f, 22.7f, -16.0f, -13.1f);
            var pumpSteps = f.R(21.3f, 22.7f, -16.0f, -13.3f);
            f.Hatch(vaultHatch);
            f.Hatch(pumpHatch);
            FloorWithHoles(root, "Floor_Front", f.R(-26f, 0f, -8f, 0f), new Rect[0], BankTop, 0.22f, m.Marble);
            FloorWithHoles(root, "Floor_Back", f.R(-8f, 0f, -17f, -8f), new[] { vaultHatch }, BankTop, 0.22f, m.Marble);
            P("Carpet_Loans", -21f, -16f, -7.7f, -0.3f, 0.026f, m.Carpet);
            P("Carpet_Manager", -25.7f, -21f, -7.7f, -0.3f, 0.026f, m.Carpet);
            P("Wood_Staff", -7.7f, -0.3f, -10.9f, -8.1f, 0.026f, m.Wood);

            // ---------------------------------------------------------- outside walls (0.3 m), windows climbable
            const float t = 0.3f, ti = 0.2f;
            WallX("North", -0.15f, -26f, 0f, t, m.BankWall, BankHeight,
                WindowAt(-23.5f, 1.6f), WindowAt(-18.5f, 1.6f), WindowAt(-14.5f, 1.6f), GlassDoorsAt(-11f), WindowAt(-7f, 1.6f), WindowAt(-3.5f, 1.6f));
            WallZ("East", -0.15f, -17f, -0.3f, t, m.BankWall, BankHeight,
                WindowAt(-9.5f, 1.4f), WindowAt(-6.6f, 1.2f), GlassDoorsAt(-4f), WindowAt(-1.6f, 1.2f));
            WallZ("West", -25.85f, -8f, -0.3f, t, m.BankWall, BankHeight, WindowAt(-4f, 1.6f));
            WallX("Back_A", -7.85f, -26f, -7.7f, t, m.BankWall, BankHeight, DoorAt(-18.5f), WindowAt(-12f, 1.6f));
            WallZ("Back_B", -7.85f, -17f, -8f, t, m.BankWall, BankHeight, DoorAt(-9.5f));
            WallX("South", -16.85f, -7.7f, -0.3f, t, m.BankWall, BankHeight);
            B("Roof_A", -26.2f, 0.2f, -8.2f, 0.2f, BankTop + BankHeight, BankTop + BankHeight + 0.3f, m.Roof);
            B("Roof_B", -8.2f, 0.2f, -17.2f, -8.2f, BankTop + BankHeight, BankTop + BankHeight + 0.3f, m.Roof);
            // Gold trim band along the top of the outside walls.
            foreach (var (x0, x1, z0, z1) in new[] { (-26.25f, 0.25f, -0.05f, 0.25f), (-0.05f, 0.25f, -17.25f, 0.25f), (-26.25f, -25.95f, -8.25f, 0.25f),
                                                     (-26.25f, -7.65f, -8.25f, -7.95f), (-8.25f, -7.95f, -17.25f, -7.95f), (-8.25f, 0.25f, -17.25f, -16.95f) })
                B("Trim", x0, x1, z0, z1, 3.55f, 3.8f, m.BankTrim);

            // ---------------------------------------------------------- inside walls (0.2 m)
            WallZ("Lobby_Loans", -16f, -7.7f, -0.3f, ti, m.BankWall, BankHeight, DoorAt(-2.5f));
            WallZ("Loans_Manager", -21f, -7.7f, -0.3f, ti, m.BankWall, BankHeight, DoorAt(-2.5f));
            WallX("Lobby_Staff", -8f, -7.7f, -0.3f, ti, m.BankWall, BankHeight, DoorAt(-4f));
            WallX("Staff_Vault", -11f, -7.7f, -0.3f, ti, m.Steel, BankHeight, GateAt(-4f));

            // Manager's office: the back 1.2 m is behind a wall you can walk through.
            PhaseWall(root, "Manager_Secret", f.P(-23.35f, -6.5f, BankTop + BankHeight * 0.5f), Vector3.forward, 4.7f, BankHeight, m.BankWall);
            Item("Bookshelf", -22.3f, -6.25f, 0f);
            Spot("Spot_ManagerSecret", -25f, -7.1f, true);
            Item("Desk", -23.4f, -3.6f, 180f);
            Item("OfficeChair", -23.4f, -4.6f, 0f);
            Item("Safe", -25.3f, -1f, 90f);
            Item("FilingCabinet", -21.5f, -0.75f, 180f);
            Item("Plant", -25.3f, -5.9f, 0f);
            Lamp("Light_Manager", -23.4f, -3.5f, 3.6f, 7f);

            // Loans office.
            Item("Desk", -18.5f, -5f, 0f);
            Item("OfficeChair", -18.5f, -6.1f, 180f);
            Item("FilingCabinet", -20.5f, -7.3f, 0f);
            Item("Bookshelf", -16.5f, -7.4f, 0f);
            Item("Plant", -20.5f, -0.8f, 0f);
            Spot("Spot_LoansCorner", -20.3f, -3.6f, false);
            Lamp("Light_Loans", -18.5f, -3.5f, 3.6f, 7f);

            // Lobby: four teller windows, a low swing gate, queue ropes, a rug to the door.
            float counterZ = -5.8f;
            foreach (float x in new[] { -14.35f, -11.25f, -8.15f, -5.05f }) Item("BankCounter", x, counterZ, 0f);
            var gateLeaf = GateLeaf(root, "Teller_Gate", f.P(-3.48f, counterZ), 0f, "GatePicket", 1.0f);
            B("Teller_Wall", -2.3f, -0.3f, counterZ - 0.35f, counterZ + 0.35f, BankTop, BankTop + 1.05f, m.BankTrim);
            Item("Stanchion", -9.3f, -3.6f, 0f);
            Item("Stanchion", -6.2f, -3.6f, 0f);
            Item("Plant", -15.4f, -0.8f, 0f);
            Item("Plant", -0.8f, -0.8f, 0f);
            Item("WaterCooler", -15.5f, -4.6f, 90f);
            P("Rug", -12.2f, -9.8f, -4.6f, -0.3f, 0.028f, m.BankTrim);
            Spot("Spot_Tellers", -8.15f, -7.2f, false);
            Sign(root, "TELLERS", f.P(-9.7f, -5.35f, 2.9f), Vector3.forward, 2.6f, 0.45f, m.BankTrim, Color.white);
            Lamp("Light_Lobby_W", -12f, -3.5f, 3.6f, 9f);
            Lamp("Light_Lobby_E", -4f, -3.5f, 3.6f, 9f);

            // Staff room.
            Item("Lockers", -6.6f, -10.55f, 0f);
            Item("CoffeeTable", -1.6f, -9.4f, 0f);
            Item("WaterCooler", -7.25f, -8.55f, 90f);
            Spot("Spot_StaffLockers", -5.4f, -10.4f, false);
            Lamp("Light_Staff", -4f, -9.5f, 3.4f, 6f);

            // Vault: deposit boxes, gold, cash, the round door swung open, a hatch in the floor.
            Item("SafeDeposit", -7.44f, -13.9f, 90f);
            Item("SafeDeposit", -6f, -16.45f, 0f);
            Item("VaultDoor", -0.62f, -14.1f, -90f);
            Item("GoldBars", -2.1f, -16.2f, 0f);
            Item("GoldBars", -1.1f, -16.2f, 0f);
            Item("GoldBars", -1.6f, -16.2f, 0f, BankTop + 0.37f);
            Item("CashCart", -6.1f, -12.1f, 0f);
            Item("Safe", -6.9f, -11.6f, 0f);
            Trapdoor(root, "Vault_Hatch", vaultHatch, m.Steel, BankTop);
            Stairs(root, "Vault_Stairs", vaultSteps, m.Concrete);
            Spot("Spot_Vault", -1.4f, -12.2f, false);
            Lamp("Light_Vault", -4f, -14f, 3.4f, 7f);

            // ---------------------------------------------------------- basement, tunnel, pump house
            const float cf = CellarFloor, cs = SlabBottom;
            void Under(string n, float x0, float x1, float z0, float z1) => B(n, x0, x1, z0, z1, cf, cs, m.Concrete);
            // Basement under the vault: x -7.7..-0.3, z -16.8..-11.2, tunnel leaves through the east wall.
            B("Basement_Floor", -8f, 0f, -17.1f, -10.9f, cf - 0.2f, cf, m.Concrete);
            Under("Basement_N", -8f, 0f, -11.2f, -10.9f);
            Under("Basement_S", -8f, 0f, -17.1f, -16.8f);
            Under("Basement_W", -8f, -7.7f, -16.8f, -11.2f);
            Under("Basement_E1", -0.3f, 0f, -16.8f, -15.8f);
            Under("Basement_E2", -0.3f, 0f, -13.4f, -11.2f);
            PhaseWall(root, "Basement_Secret", f.P(-6.6f, -14f, (cf + cs) * 0.5f), Vector3.right, 5.6f, cs - cf, m.Concrete);
            Prop(root, "StorageShelf", f.P(-1f, -12f, cf), 180f);
            Prop(root, "BoxStack", f.P(-1.2f, -16.2f, cf), 20f);
            Spot("Spot_Basement", -1.2f, -13.1f, true, cf);
            Spot("Spot_BasementSecret", -7.2f, -14f, true, cf);
            Lamp("Light_Basement", -3.7f, -12.4f, -0.7f, 7f);

            // Tunnel under the street, 2.4 m wide.
            B("Tunnel_Floor", 0f, 18.7f, -16.1f, -13.1f, cf - 0.2f, cf, m.Concrete);
            Under("Tunnel_N", 0f, 18.7f, -13.4f, -13.1f);
            Under("Tunnel_S", 0f, 18.7f, -16.1f, -15.8f);
            for (float x = 2f; x < 18f; x += 4f) Lamp("Light_Tunnel", x, -14.6f, -0.6f, 5f);
            Spot("Spot_Tunnel", 10f, -14.6f, true, cf);

            // Room under the pump house, the tunnel coming in from the west.
            B("Pump_Under_Floor", 18.7f, 24.3f, -17.5f, -12f, cf - 0.2f, cf, m.Concrete);
            Under("Pump_Under_N", 18.7f, 24.3f, -12.3f, -12f);
            Under("Pump_Under_S", 18.7f, 24.3f, -17.5f, -17.2f);
            Under("Pump_Under_E", 24f, 24.3f, -17.2f, -12.3f);
            Under("Pump_Under_W1", 18.7f, 19f, -17.2f, -15.8f);
            Under("Pump_Under_W2", 18.7f, 19f, -13.4f, -12.3f);
            Stairs(root, "Pump_Stairs", pumpSteps, m.Concrete);
            Lamp("Light_PumpUnder", 20.5f, -14.6f, -0.7f, 6f);

            // Pump house: brick hut in the park with a door, windows and the hatch.
            FloorWithHoles(root, "Pump_Floor", f.R(19f, 24f, -17f, -11.5f), new[] { pumpHatch }, BankTop, 0.22f, m.Concrete);
            const float pt = 0.25f, ph = 3.0f;
            WallX("Pump_S", -16.875f, 19f, 24f, pt, m.Brick, ph, WindowAt(21.5f, 1.2f));
            WallX("Pump_N", -11.625f, 19f, 24f, pt, m.Brick, ph, DoorAt(22.6f));
            WallZ("Pump_W", 19.125f, -16.75f, -11.75f, pt, m.Brick, ph, WindowAt(-14.2f, 1.2f));
            WallZ("Pump_E", 23.875f, -16.75f, -11.75f, pt, m.Brick, ph, WindowAt(-14.2f, 1.2f));
            B("Pump_Roof", 18.8f, 24.2f, -17.2f, -11.3f, BankTop + ph, BankTop + ph + 0.25f, m.Roof);
            Trapdoor(root, "Pump_Hatch", pumpHatch, m.Concrete, BankTop);
            Item("StorageShelf", 19.5f, -12.9f, 90f);
            Item("BoxStack", 23.3f, -16.3f, 0f);
            Sign(root, "PUMP HOUSE", f.P(21f, -11.48f, 2.7f), Vector3.forward, 2f, 0.4f, m.Board, Color.white);
            Lamp("Light_Pump", 21.5f, -14.3f, 2.7f, 6f);
            Spot("Spot_Pump", 23.3f, -15.4f, false);

            // ---------------------------------------------------------- outside: signs, lawn, courtyard, drive
            Sign(root, "SPIRAL SAVINGS BANK", f.P(-11f, 0.04f, 3.15f), Vector3.forward, 7f, 0.75f, m.BankTrim, Color.white);
            Sign(root, "BANK", f.P(0.04f, -4f, 3.15f), Vector3.right, 3f, 0.75f, m.BankTrim, Color.white);
            P("Path_Front", -12.2f, -9.8f, 0f, 8.2f, 0.016f, m.Paving);
            P("Path_East", 0f, 5.5f, -5.2f, -2.8f, 0.016f, m.Paving);
            Item("Flagpole", -17f, 3.5f, 0f, 0f);
            Item("Bench", -15f, 1.2f, 180f, 0f);
            Item("Bench", -7f, 1.2f, 180f, 0f);
            Item("TrashCan", -8.9f, 1.3f, 0f, 0f);
            Item("Planter", -20.5f, 1f, 0f, 0f);
            Item("Planter", -3f, 1f, 0f, 0f);
            Item("BikeRack", 1.4f, -8f, 90f, 0f);

            // Courtyard behind the V: staff parking, a fenced dumpster, the drive-through ATM, the drive out to the street.
            P("Courtyard", -23f, -8f, -17.5f, -8.05f, 0.014f, m.Lot);
            P("Drive", -8f, 3.3f, -21f, -17.25f, 0.014f, m.Lot);
            foreach (var (x, car) in new[] { (-21.6f, "Car_White"), (-15.4f, "Car_Blue") })
            {
                Item(car, x, -11.2f, 0f, 0f);
                Item("ParkingStop", x, -8.8f, 0f, 0f);
            }
            FenceLine(root, "Corral", RectLine(f.R(-23.2f, -19.6f, -17.4f, -14.6f)), "FenceWood", 1.95f, GateOn(3.6f + 2.8f + 1.8f, "GateWood", true));
            Item("Dumpster", -21.4f, -16.2f, 0f, 0f);
            Item("RecycleBin", -19.95f, -15.1f, 0f, 0f);
            Spot("Spot_Corral", -22.6f, -15.2f, false, 0f);
            Item("ATM", -8.42f, -14f, -90f, 0f);
            Item("Bollard", -9.6f, -12.6f, 0f, 0f);
            Item("Bollard", -9.6f, -15.4f, 0f, 0f);
            StopSign(root, f.P(2.4f, -21.7f), Vector3.left);
            Item("LampPost", -12f, -16.8f, 0f, 0f);
            Spot("Spot_ATM", -9.2f, -16.6f, false, 0f);

            f.Place(BankCorner, BankYaw);
            return new List<Rect>(f.GroundHoles());
        }
    }
}
